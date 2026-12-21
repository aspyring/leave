"use client";

import { redirect } from "next/navigation";
import { LogOut } from "lucide-react";
import { focusAuthFailure, useAuth } from "@/components/auth-provider";
import { Button } from "@/components/ui/button";
import type { CurrentUser } from "@/lib/auth";

/** Uses the same role set as the decoded session rather than accepting arbitrary route names. */
type Role = CurrentUser["role"];

/** Selects the landing route for a recognised identity. */
export function homeFor(role: Role) {
  return role === "Employee" ? "/employee" : "/manager";
}

/**
 * Redirects missing or mismatched identities before rendering protected children. The role prop
 * controls navigation, not API permission.
 * @remarks Keying the dashboard by account discards the previous user's forms, cached views and
 * drafts even when both accounts have the same role.
 */
export function RoleHome({ role, children }: { role: Role; children: React.ReactNode }) {
  const { user, pending, error, signOut } = useAuth();
  if (!user) redirect("/login");
  if (role !== user.role) redirect(homeFor(user.role));

  return (
    <div key={user.id} data-dashboard="" className="mx-auto max-w-5xl space-y-5 wrap-anywhere">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h1 className="text-sm font-semibold text-primary">{role} home</h1>
          <p className="text-xl font-semibold">{user.displayName}</p>
          <p className="text-sm text-muted-foreground">{user.email}</p>
        </div>
        <Button onClick={signOut} disabled={pending} variant="outline" className="h-10">
          <LogOut aria-hidden /> {pending ? "Signing out…" : "Sign out"}
        </Button>
      </div>
      {error && <p ref={focusAuthFailure} tabIndex={-1} role="alert" className="text-sm text-destructive">{error}</p>}
      {children}
    </div>
  );
}
