import type { Metadata } from "next";
import { CalendarCheck } from "lucide-react";
import { AuthProvider } from "@/components/auth-provider";
import "./globals.css";

/** Provides a common page title and description without embedding any user information. */
export const metadata: Metadata = {
  title: "Leave Management",
  description: "Sign in to your Leave Management account.",
};

/**
 * Shares one session provider across routes. Dashboard content opts into a wider card; the
 * decorative landscape is hidden from assistive technology.
 */
export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="en" className="font-sans">
      <body className="bg-[#f3f6f5]">
        <main className="flex min-h-dvh items-center justify-center px-4 py-16">
          <div className="w-full max-w-md overflow-hidden rounded-2xl border bg-card shadow-lg shadow-teal-950/5 has-[[data-dashboard]]:max-w-4xl">
            <header className="relative isolate flex h-28 items-start gap-2 bg-[#e0f1eb] px-6 pt-7 font-semibold tracking-tight text-teal-950 sm:px-9">
              <CalendarCheck aria-hidden /> Leave Management
              <svg aria-hidden="true" viewBox="0 0 448 112" className="absolute right-0 bottom-0 -z-10 w-full max-w-md sm:[main:has([data-dashboard])_&]:mask-l-from-70%">
                <circle cx="365" cy="59" r="28" fill="#f8c77b" />
                <path fill="#aacfc1" d="M130 112Q220 74 274 79T448 47V112Z" />
                <path fill="#60a699" d="M0 69Q56 65 154 96T448 68V112H0Z" />
                <path fill="#175e56" d="M0 91Q80 118 220 98T448 82V112H0Z" />
              </svg>
            </header>
            <div className="flex flex-col items-center p-6 sm:p-9">
              <AuthProvider>
                <div className="w-full">{children}</div>
              </AuthProvider>
            </div>
          </div>
        </main>
      </body>
    </html>
  );
}
