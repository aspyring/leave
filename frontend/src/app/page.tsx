"use client";

import { redirect } from "next/navigation";
import { useAuth } from "@/components/auth-provider";
import { homeFor } from "@/components/role-home";

/** Routes the resolved browser session without trying to read the API cookie in the page. */
export default function Home() {
  const { user } = useAuth();
  redirect(user ? homeFor(user.role) : "/login");
}
