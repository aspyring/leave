"use client";

import { redirect } from "next/navigation";
import { useAuth } from "@/components/auth-provider";
import { LoginForm } from "@/components/login-form";
import { homeFor } from "@/components/role-home";

export default function LoginPage() {
  const { user } = useAuth();
  if (user) redirect(homeFor(user.role));
  return <LoginForm />;
}
