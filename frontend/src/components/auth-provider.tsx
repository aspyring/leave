"use client";

import { createContext, useCallback, useContext, useEffect, useState } from "react";
import { Button } from "@/components/ui/button";
import { ApiError } from "@/lib/api";
import { currentUser, login, logout, type CurrentUser } from "@/lib/auth";

/** Distinguishes an unresolved or unavailable check from a confirmed signed-out session. */
type Session =
  | { status: "checking" }
  | { status: "unavailable"; error: string }
  | { status: "ready"; user: CurrentUser | null; notice?: string };

/**
 * Shares a display identity, account actions and feedback. A protected API call can expire the
 * local session without reading the token.
 */
type Auth = {
  user: CurrentUser | null;
  notice?: string;
  pending: boolean;
  error: string | null;
  signIn: (email: string, password: string) => Promise<void>;
  signOut: () => Promise<void>;
  expireSession: () => void;
  notify: (message: string) => void;
};

/** A missing provider is a programming error, distinct from a signed-out user. */
const AuthContext = createContext<Auth | null>(null);

/**
 * Returns the resolved session and actions.
 * @throws Error outside the application session provider.
 */
export function useAuth() {
  const auth = useContext(AuthContext);
  if (!auth) throw new Error("AuthProvider is required");
  return auth;
}

/** Maps infrastructure and validation failures to guidance without exposing raw response bodies. */
function failure(error: unknown) {
  if (!(error instanceof ApiError)) return "Could not reach the service. Check your connection and retry.";
  if (error.status === 403) return "Access denied. Check that you are using the correct site address.";
  if (error.status === 400) return "Check your email and password and try again.";
  return "The service returned an error. Please try again later.";
}

/** Disabling the submitting button may have released focus. Do not interrupt an active input. */
export function focusAuthFailure(node: HTMLParagraphElement | null) {
  if (node && document.activeElement === document.body) node.focus();
}

/** Repeated session failures replace Retry, so announce the new explanation first. */
function focusError(node: HTMLParagraphElement | null) {
  node?.focus();
}

/** A previously recognised session has become unusable. This is not a confirmed voluntary sign-out. */
const expired: Session = {
  status: "ready", user: null, notice: "Your session is no longer valid. Please sign in again.",
};

/**
 * Treats only a 401 as absence of a usable session. Other failures must not silently show the
 * login form.
 */
async function readSession(signal?: AbortSignal) {
  try {
    return await currentUser(signal);
  } catch (cause) {
    if (cause instanceof ApiError && cause.status === 401) return null;
    throw cause;
  }
}

/**
 * Restores identity before mounting routes and rechecks signed-in sessions while visible.
 * Unavailable checks hide protected content and offer a retry.
 * @remarks Tabs share the host cookie, not React state. Visibility changes and periodic reads
 * detect account changes, but do not provide instantaneous cross-tab synchronisation.
 */
export function AuthProvider({ children }: { children: React.ReactNode }) {
  const [session, setSession] = useState<Session>({ status: "checking" });
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [toast, setToast] = useState("");

  /**
   * Clears account feedback and removes protected views when an API call reports lost
   * authentication.
   */
  const expireSession = useCallback(() => {
    setToast("");
    setError(null);
    setSession(expired);
  }, []);

  useEffect(() => {
    if (!toast) return;
    const timer = setTimeout(() => setToast(""), 4000);
    return () => clearTimeout(timer);
  }, [toast]);

  // Cancel outstanding reads when a mutation starts so stale responses cannot
  // restore the previous identity after sign-out.
  const checking = session.status === "checking";
  const account = session.status === "ready" ? session.user?.id : undefined;
  const role = session.status === "ready" ? session.user?.role : undefined;
  const signedIn = account !== undefined;
  useEffect(() => {
    if (pending || (!checking && !signedIn)) return;
    let controller: AbortController | undefined;

    /**
     * Supersedes the previous read. Check the signal even after decoding so a late response cannot
     * replace a newer identity.
     */
    async function check() {
      controller?.abort();
      controller = new AbortController();
      const { signal } = controller;
      try {
        const user = await readSession(signal);
        if (signal.aborted) return;
        if (user) {
          // Revalidation may miss another tab's sign-out entirely. Do not silently move
          // an open workflow into a different role or clear the other tab's valid cookie.
          const roleChanged = role !== undefined && role !== user.role;
          if (user.id !== account || roleChanged) {
            setToast("");
            setError(null);
          }
          setSession(roleChanged ? {
            status: "ready", user: null, notice: "Your role changed in another tab. Please sign in again.",
          } : { status: "ready", user });
          return;
        }
        setError(null);
        setToast("");
        // A cold 401 cannot distinguish an expired cookie from a first visit.
        const protectedPage = ["/employee", "/manager"].includes(window.location.pathname);
        setSession(signedIn ? expired : {
          status: "ready", user: null,
          notice: protectedPage ? "Sign in to continue. Your session may have expired." : undefined,
        });
      } catch (cause) {
        if (signal.aborted) return;
        setError(null);
        setToast("");
        setSession({ status: "unavailable", error: failure(cause) });
      }
    }

    if (checking) {
      void check();
      return () => controller?.abort();
    }

    /** Avoids background polling while still rechecking when the tab becomes visible. */
    function checkVisible() {
      if (!document.hidden) void check();
    }
    const timer = setInterval(checkVisible, 60_000);
    document.addEventListener("visibilitychange", checkVisible);
    return () => {
      controller?.abort();
      clearInterval(timer);
      document.removeEventListener("visibilitychange", checkVisible);
    };
  }, [checking, signedIn, pending, account, role]);

  /**
   * Confirms that the browser sends back a usable cookie for the same account before entering a
   * dashboard.
   */
  async function signIn(email: string, password: string) {
    if (pending) return;
    setPending(true);
    setError(null);
    setToast("");
    try {
      const identity = await login(email, password);
      const user = await readSession();
      if (!user || user.id !== identity.id) {
        setError("Could not confirm your session. Allow cookies and try again.");
        return;
      }
      setSession({ status: "ready", user });
      setToast("Signed in successfully.");
    } catch (cause) {
      setError(cause instanceof ApiError && cause.status === 401
        ? "Incorrect email or password. Please try again."
        : failure(cause));
    } finally {
      setPending(false);
    }
  }

  /**
   * Requests deletion and verifies the resulting identity. A failed confirmation must not be
   * announced as success.
   */
  async function signOut() {
    if (pending) return;
    setPending(true);
    setError(null);
    setToast("");
    try {
      await logout();
      // Confirm the browser no longer has a usable session before reporting success.
      const user = await readSession();
      setSession({ status: "ready", user });
      if (user) {
        setError("Your session is still active. Please sign out again.");
      } else {
        setToast("Signed out successfully.");
      }
    } catch (cause) {
      if (cause instanceof ApiError && cause.status === 401) {
        setSession(expired);
      } else {
        setError("Sign-out not confirmed. " + failure(cause));
      }
    } finally {
      setPending(false);
    }
  }

  if (session.status === "checking") return <h1 className="view-title"><span role="status">Checking your session…</span></h1>;
  if (session.status === "unavailable") {
    return (
      <div className="panel mx-auto max-w-sm space-y-4 text-center">
        <h1 className="text-xl font-semibold">Session unavailable</h1>
        <p role="alert" tabIndex={-1} ref={focusError}>Could not verify your session. {session.error}</p>
        <Button onClick={() => setSession({ status: "checking" })}>Retry</Button>
      </div>
    );
  }

  return (
    <AuthContext value={{ user: session.user, notice: session.notice, pending, error, signIn, signOut, expireSession, notify: setToast }}>
      <div role="status" className="mb-5 mx-auto w-fit max-w-full wrap-anywhere rounded-lg bg-primary px-4 py-3 text-sm text-primary-foreground shadow-md empty:hidden">
        {toast}
      </div>
      {children}
    </AuthContext>
  );
}
