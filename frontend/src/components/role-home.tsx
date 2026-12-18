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

export function RoleHome({ role }: { role: Role }) {
  const { user, pending, error, signOut } = useAuth();
  if (!user) redirect("/login");
  if (role !== user.role) redirect(homeFor(user.role));

  return (
    <div className="space-y-5 wrap-anywhere">
      <h1 className="text-2xl font-semibold tracking-tight">{role} home</h1>
      <div>
        <p className="font-medium">{user.displayName}</p>
        <p className="text-sm text-muted-foreground">{user.email}</p>
      </div>
      {error && <p role="alert" className="text-sm text-destructive">{error}</p>}
      <Button onClick={signOut} disabled={pending} variant="outline" className="h-11 w-full">
        <LogOut aria-hidden /> {pending ? "Signing out…" : "Sign out"}
      </Button>
    </div>
  );
}
