"use client";

import { createContext, useCallback, useContext, useEffect, useState } from "react";
import { Button } from "@/components/ui/button";
import { ApiError } from "@/lib/api";
import { currentUser, login, logout, type CurrentUser } from "@/lib/auth";

type Session =
  | { status: "checking" }
  | { status: "unavailable"; error: string }
  | { status: "ready"; user: CurrentUser | null; notice?: string };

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

const AuthContext = createContext<Auth | null>(null);

export function useAuth() {
  const auth = useContext(AuthContext);
  if (!auth) throw new Error("AuthProvider is required");
  return auth;
}

function failure(error: unknown) {
  if (!(error instanceof ApiError)) return "Could not reach the service. Check your connection and retry.";
  if (error.status === 403) return "Access denied. Check that you are using the correct site address.";
  if (error.status === 400) return "Check your email and password and try again.";
  return "The service returned an error. Please try again later.";
}

const expired: Session = {
  status: "ready", user: null, notice: "Your session is no longer valid. Please sign in again.",
};

async function readSession(signal?: AbortSignal) {
  try {
    return await currentUser(signal);
  } catch (cause) {
    if (cause instanceof ApiError && cause.status === 401) return null;
    throw cause;
  }
}

export function AuthProvider({ children }: { children: React.ReactNode }) {
  const [session, setSession] = useState<Session>({ status: "checking" });
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [toast, setToast] = useState("");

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
  const signedIn = session.status === "ready" && !!session.user;
  useEffect(() => {
    if (pending || (!checking && !signedIn)) return;
    let controller: AbortController | undefined;

    async function check() {
      controller?.abort();
      controller = new AbortController();
      const { signal } = controller;
      try {
        const user = await readSession(signal);
        if (signal.aborted) return;
        if (user) {
          setSession({ status: "ready", user });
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
  }, [checking, signedIn, pending]);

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

  if (session.status === "checking") return <p role="status">Checking your session…</p>;
  if (session.status === "unavailable") {
    return (
      <div className="max-w-sm space-y-4 text-center">
        <p role="alert">Could not verify your session. {session.error}</p>
        <Button onClick={() => setSession({ status: "checking" })}>Retry</Button>
      </div>
    );
  }

  return (
    <AuthContext value={{ user: session.user, notice: session.notice, pending, error, signIn, signOut, expireSession, notify: setToast }}>
      <div role="status" className="fixed top-4 z-10 rounded-lg bg-primary px-4 py-3 text-sm text-primary-foreground shadow-md empty:hidden">
        {toast}
      </div>
      {children}
    </AuthContext>
  );
}
