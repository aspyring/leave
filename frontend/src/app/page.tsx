"use client";

import { useState } from "react";
import { Button } from "@/components/ui/button";

const apiBaseUrl = process.env.NEXT_PUBLIC_API_BASE_URL ?? "http://localhost:8080";

export default function Home() {
  const [checking, setChecking] = useState(false);
  const [status, setStatus] = useState("");

  async function checkConnection() {
    setChecking(true);
    setStatus("Checking connection…");

    try {
      const response = await fetch(new URL("/api/health/database", apiBaseUrl), {
        credentials: "include",
        cache: "no-store",
        signal: AbortSignal.timeout(8000),
      });

      const result: { status?: string } = await response.json();
      setStatus(response.ok && result.status === "ok"
        ? "API and PostgreSQL are reachable."
        : "The API responded, but the database check did not pass.");
    } catch {
      setStatus("Could not reach the API.");
    } finally {
      setChecking(false);
    }
  }

  return (
    <main className="mx-auto max-w-xl space-y-4 px-6 py-16">
      <h1 className="text-3xl font-semibold">Leave Management</h1>
      <Button onClick={checkConnection} disabled={checking}>
        Check API and database
      </Button>
      <p role="status">{status}</p>
    </main>
  );
}
