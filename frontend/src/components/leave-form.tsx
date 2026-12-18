"use client";

import { useEffect, useRef, useState, type FormEvent } from "react";
import { ArrowLeft, LoaderCircle } from "lucide-react";
import { useAuth } from "@/components/auth-provider";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { ApiError } from "@/lib/api";
import { submitRequest } from "@/lib/employee";
import type { LeaveInput } from "@/lib/leave";

type Errors = Partial<Record<keyof LeaveInput, string>>;

const businessDate = new Intl.DateTimeFormat("en-CA", {
  timeZone: "Indian/Mauritius", year: "numeric", month: "2-digit", day: "2-digit",
});

function todayInMauritius() {
  const parts = Object.fromEntries(businessDate.formatToParts(new Date()).map(({ type, value }) => [type, value]));
  return `${parts.year}-${parts.month}-${parts.day}`;
}

function validate(start: string, end: string) {
  const errors: Errors = {};
  if (!start) errors.startDate = "Enter a valid start date.";
  else if (start.length !== 10 || start >= "9999-12-31") errors.startDate = "Choose an earlier start date.";
  else if (start < todayInMauritius()) errors.startDate = "Start date cannot be before today in Mauritius.";

  if (!end) errors.endDate = "Enter a valid end date.";
  else if (end.length !== 10 || end >= "9999-12-31") errors.endDate = "Choose an earlier end date.";
  else if (start && end < start) errors.endDate = "End date must be on or after start date.";
  else if (start && start.slice(0, 4) !== end.slice(0, 4)) {
    errors.endDate = "Choose dates in the same calendar year.";
  }
  return errors;
}

async function validationErrors(response?: Response) {
  const problem = await response?.json().catch(() => null);
  const errors: Errors = {};
  for (const field of ["leaveTypeCode", "startDate", "endDate"] as const) {
    const messages = problem?.errors?.[field];
    if (Array.isArray(messages) && typeof messages[0] === "string") errors[field] = messages[0];
  }
  return errors;
}

export function LeaveForm({ back }: { back: () => void }) {
  const { expireSession, notify, pending } = useAuth();
  const [errors, setErrors] = useState<Errors>({});
  const [failure, setFailure] = useState("");
  const [saving, setSaving] = useState(false);
  const [uncertain, setUncertain] = useState(false);
  const form = useRef<HTMLFormElement>(null);

  const [attempt, setAttempt] = useState(0);
  useEffect(() => {
    if (!saving && attempt) {
      form.current?.querySelector<HTMLElement>('[aria-invalid="true"], [role="alert"]')?.focus();
    }
  }, [attempt, saving]);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (saving || pending || uncertain) return;
    const fields = new FormData(event.currentTarget);
    const leaveTypeCode = fields.get("leaveTypeCode");
    const startDate = String(fields.get("startDate") ?? "");
    const endDate = String(fields.get("endDate") ?? "");
    const invalid = validate(startDate, endDate);
    setAttempt(count => count + 1);
    setFailure("");
    if (leaveTypeCode !== "Annual" && leaveTypeCode !== "Sick") {
      setErrors({ ...invalid, leaveTypeCode: "Select a leave type." });
      return;
    }
    setErrors(invalid);
    if (Object.keys(invalid).length) return;

    setSaving(true);
    try {
      const saved = await submitRequest({ leaveTypeCode, startDate, endDate });
      if (!form.current) return;
      notify(`${saved.leaveTypeCode} leave submitted. Request #${saved.id} is ${saved.status}.`);
      back();
    } catch (cause) {
      if (!form.current) return;
      const status = cause instanceof ApiError ? cause.status : null;
      if (status === 401) return expireSession();
      if (status === 403) setFailure("Access denied. Check your account and site address.");
      else if (status === 409) {
        setErrors({ startDate: "These dates overlap a pending or approved request. Choose another range." });
      } else if (cause instanceof ApiError && status === 400) {
        const issues = await validationErrors(cause.validation);
        setErrors(issues);
        if (!Object.keys(issues).length) setFailure("Check your leave type and dates and try again.");
      } else {
        setUncertain(true);
        setFailure("We couldn’t confirm whether your request was saved. Check My requests before submitting again.");
      }
    } finally {
      setSaving(false);
    }
  }

  return (
    <form method="post" ref={form} noValidate onSubmit={submit} className="space-y-6">
      <p className="text-sm text-muted-foreground">
        Choose dates in the same calendar year, starting today or later in Mauritius. Include at least one weekday.
      </p>
      <fieldset disabled={saving || uncertain || pending} className="grid min-w-0 gap-5 text-sm sm:grid-cols-2">
        <div className="space-y-2 sm:col-span-2">
          <label htmlFor="leaveTypeCode" className="font-medium">Leave type</label>
          <select id="leaveTypeCode" name="leaveTypeCode" required defaultValue=""
            aria-invalid={!!errors.leaveTypeCode} aria-describedby={errors.leaveTypeCode ? "type-error" : undefined}
            onChange={() => setErrors({ ...errors, leaveTypeCode: undefined })}
            className="h-11 w-full rounded-lg border border-neutral-500 bg-background px-3 focus-visible:outline-2 focus-visible:outline-teal-800 aria-invalid:border-destructive">
            <option value="">Select a leave type</option>
            <option>Annual</option>
            <option>Sick</option>
          </select>
          {errors.leaveTypeCode && <p id="type-error" role="alert" className="text-destructive">{errors.leaveTypeCode}</p>}
        </div>
        {(["startDate", "endDate"] as const).map(field => (
          <div key={field} className="min-w-0 space-y-2">
            <label htmlFor={field} className="font-medium">{field === "startDate" ? "Start date" : "End date"}</label>
            <Input type="date" id={field} name={field} required max="9999-12-30"
              aria-invalid={!!errors[field]} aria-describedby={errors[field] ? `${field}-error` : undefined}
              onChange={() => setErrors({ leaveTypeCode: errors.leaveTypeCode })}
              className="h-11 border-neutral-500 px-3" />
            {errors[field] && <p id={`${field}-error`} role="alert" className="text-destructive">{errors[field]}</p>}
          </div>
        ))}
      </fieldset>
      {failure && <p role="alert" tabIndex={-1} className="text-sm text-destructive">{failure}</p>}
      <div className="flex flex-wrap justify-between gap-3">
        <Button type="button" variant="outline" className="h-11" disabled={saving} onClick={back}>
          <ArrowLeft aria-hidden /> My requests
        </Button>
        <Button type="submit" disabled={saving || uncertain || pending} className="h-11 bg-teal-900 px-5 hover:bg-teal-950">
          {saving ? <><LoaderCircle aria-hidden className="motion-safe:animate-spin" /> Submitting…</> : "Submit request"}
        </Button>
      </div>
    </form>
  );
}
