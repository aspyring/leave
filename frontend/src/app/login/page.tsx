"use client";

import { redirect } from "next/navigation";
import { useAuth } from "@/components/auth-provider";
import { LoginForm } from "@/components/login-form";
import { homeFor } from "@/components/role-home";

/**
 * Offers credentials only to signed-out visitors. A restored identity goes straight to its role
 * home.
 */
export default function LoginPage() {
  const { user } = useAuth();
  if (user) redirect(homeFor(user.role));
  return <LoginForm />;
}
