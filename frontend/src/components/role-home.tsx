"use client";

import { redirect } from "next/navigation";
import { LogOut } from "lucide-react";
import { useAuth } from "@/components/auth-provider";
import { Button } from "@/components/ui/button";
import type { CurrentUser } from "@/lib/auth";

type Role = CurrentUser["role"];

export function homeFor(role: Role) {
  return role === "Employee" ? "/employee" : "/manager";
}

export function RoleHome({ role, children }: { role: Role; children?: React.ReactNode }) {
  const { user, pending, error, signOut } = useAuth();
  if (!user) redirect("/login");
  if (role !== user.role) redirect(homeFor(user.role));

  return (
    <div key={user.id} data-employee={role === "Employee" ? "" : undefined} className="space-y-5 wrap-anywhere">
      <div className={children ? "flex flex-wrap items-center justify-between gap-3" : "space-y-5"}>
        <div>
          <h1 className={children ? "text-sm text-teal-800" : "mb-5 text-2xl font-semibold tracking-tight"}>{role} home</h1>
          <p className="font-medium">{user.displayName}</p>
          <p className="text-sm text-muted-foreground">{user.email}</p>
        </div>
        <Button onClick={signOut} disabled={pending} variant="outline" className={children ? "h-10" : "h-11 w-full"}>
          <LogOut aria-hidden /> {pending ? "Signing out…" : "Sign out"}
        </Button>
      </div>
      {error && <p role="alert" className="text-sm text-destructive">{error}</p>}
      {children}
    </div>
  );
}
