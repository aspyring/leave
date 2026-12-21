"use client";

import { useState, type FormEvent } from "react";
import { ArrowRight, Eye, EyeOff, LoaderCircle } from "lucide-react";
import { useAuth } from "@/components/auth-provider";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";

/** Local field guidance, distinct from a failed server authentication attempt. */
type Errors = { email?: string; password?: string };

/** Collects credentials with labelled controls and associates each validation error with its field. */
export function LoginForm() {
  const { signIn, pending, error, notice } = useAuth();
  const [visible, setVisible] = useState(false);
  const [errors, setErrors] = useState<Errors>({});

  /**
   * Focuses the first invalid control, prevents another attempt while pending and preserves password
   * whitespace. Only the API verifies credentials.
   */
  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (pending) return;
    const fields = event.currentTarget.elements;
    const email = fields.namedItem("email") as HTMLInputElement;
    const password = fields.namedItem("password") as HTMLInputElement;
    const invalid: Errors = {};

    if (!email.value.trim()) invalid.email = "Enter your email address.";
    else if (email.validity.typeMismatch || email.value.trim().length > 254) {
      invalid.email = "Enter a valid email address of up to 254 characters.";
    }
    if (!password.value) invalid.password = "Enter your password.";
    else if (password.value.length > 1024) invalid.password = "Use at most 1,024 characters.";

    setErrors(invalid);
    if (invalid.email || invalid.password) {
      (invalid.email ? email : password).focus();
      return;
    }
    setVisible(false);
    void signIn(email.value.trim(), password.value);
  }

  return (
    <div className="panel mx-auto max-w-md sm:mt-[10vh] sm:p-8">
      <h1 className="text-3xl font-semibold tracking-tight">Sign in</h1>
      <p className="mt-2 text-sm text-muted-foreground">
        {notice ?? "Use your work email and password to continue."}
      </p>
      <form method="post" noValidate onSubmit={submit} className="mt-7 space-y-5">
        <div className="space-y-2">
          <label htmlFor="email" className="text-sm font-medium">Email address</label>
          <Input
            id="email" name="email" type="email" autoComplete="username"
            placeholder="you@example.com" required readOnly={pending}
            aria-invalid={!!errors.email} aria-describedby={errors.email ? "email-error" : undefined}
            onChange={() => setErrors({ ...errors, email: undefined })}
            className="h-11 border-input px-3"
          />
          {errors.email && <p id="email-error" role="alert" className="text-sm text-destructive">{errors.email}</p>}
        </div>
        <div className="space-y-2">
          <label htmlFor="password" className="text-sm font-medium">Password</label>
          <div className="relative">
            <Input
              id="password" name="password" type={visible ? "text" : "password"}
              autoComplete="current-password" required readOnly={pending}
              aria-invalid={!!errors.password} aria-describedby={errors.password ? "password-error" : undefined}
              onChange={() => setErrors({ ...errors, password: undefined })}
              className="h-11 border-input pr-12 pl-3"
            />
            <Button
              type="button" variant="ghost" size="icon" disabled={pending}
              className="absolute top-1 right-1 size-9"
              aria-label={visible ? "Hide password" : "Show password"}
              onClick={() => setVisible(!visible)}
            >
              {visible ? <EyeOff aria-hidden /> : <Eye aria-hidden />}
            </Button>
          </div>
          {errors.password && <p id="password-error" role="alert" className="text-sm text-destructive">{errors.password}</p>}
        </div>
        {error && <p role="alert" className="text-sm text-destructive">{error}</p>}
        <Button type="submit" disabled={pending} className="mt-2 h-11 w-full gap-2">
          {pending ? <>Signing in… <LoaderCircle className="motion-safe:animate-spin" aria-hidden /></> : <>Sign in <ArrowRight aria-hidden /></>}
        </Button>
      </form>
    </div>
  );
}
