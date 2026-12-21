import type { Metadata } from "next";
import { ThemeProvider } from "next-themes";
import { CalendarCheck } from "lucide-react";
import { AuthProvider } from "@/components/auth-provider";
import { ThemePicker } from "@/components/theme-picker";
import "./globals.css";

export const metadata: Metadata = {
  title: "Leave Management",
  description: "Request and review leave.",
};

/** Keep appearance outside the session. Only the root class and colour scheme change before hydration. */
export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="en" suppressHydrationWarning>
      <body>
        <ThemeProvider attribute="class" defaultTheme="system" enableSystem disableTransitionOnChange>
          <header className="border-b bg-card">
            <div className="mx-auto flex max-w-[68rem] flex-wrap items-center justify-between gap-3 px-4 py-4 sm:px-8">
              <div className="flex items-center gap-2.5 text-lg font-semibold tracking-tight">
                <CalendarCheck aria-hidden className="size-9 rounded-lg bg-primary p-2 text-primary-foreground" />
                Leave Management
              </div>
              <ThemePicker />
            </div>
          </header>
          <main className="mx-auto max-w-[68rem] px-4 py-6 sm:px-8 sm:py-8">
            <AuthProvider>{children}</AuthProvider>
          </main>
        </ThemeProvider>
      </body>
    </html>
  );
}
