"use client";

import { useEffect, useRef, useState, type FormEvent } from "react";
import { ArrowLeft, LoaderCircle } from "lucide-react";
import { useAuth } from "@/components/auth-provider";
import { Button } from "@/components/ui/button";
import { LeaveDatePicker } from "@/components/leave-date-picker";
import { ApiError } from "@/lib/api";
import { allocationYears } from "@/lib/balances";
import { getHolidays, submitRequest } from "@/lib/employee";
import { LeaveBalances } from "@/components/leave-balances";
import { duration } from "@/components/request-details";
import { assessDates, isWeekend, todayInMauritius, type HolidayCalendar } from "@/lib/working-days";
import type { LeaveInput } from "@/lib/leave";

/**
 * Keeps a failed or pending calendar distinct from an empty set of exclusions. The request key
 * hides stale results synchronously; aborting the old read prevents a late response taking over.
 */
function useHolidays(year: number) {
  const { user, expireSession } = useAuth();
  const [retry, setRetry] = useState(0);
  const [snapshot, setSnapshot] = useState<{ key: string; rows: HolidayCalendar | null }>();
  const key = `${user?.id}:${year}:${retry}`;
  // Drop the previous snapshot even when the user switches years and immediately switches back.
  if (snapshot && snapshot.key !== key) setSnapshot(undefined);
  const supported = allocationYears.includes(year);
  useEffect(() => {
    if (!supported) return;
    const controller = new AbortController();
    const { signal } = controller;
    getHolidays(year, signal).then(rows => {
      if (!signal.aborted) setSnapshot({ key, rows });
    }).catch(error => {
      if (signal.aborted) return;
      if (error instanceof ApiError && error.status === 401) return expireSession();
      setSnapshot({ key, rows: null });
    });
    return () => controller.abort();
  }, [year, key, supported, expireSession]);

  const rows = snapshot?.key === key ? snapshot.rows : undefined;
  return { supported, rows: rows ?? undefined, failed: rows === null, retry: () => setRetry(n => n + 1) };
}

/** Maps recognised submission fields to the guidance shown beside their controls. */
type Errors = Partial<Record<keyof LeaveInput, string>>;

/**
 * Takes the first message for each known field from a validation problem. An unreadable or
 * unfamiliar body leaves the form to show general guidance.
 */
async function validationErrors(response?: Response) {
  const problem = await response?.json().catch(() => null);
  const errors: Errors = {};
  for (const field of ["leaveTypeCode", "startDate", "endDate"] as const) {
    const messages = problem?.errors?.[field];
    if (Array.isArray(messages) && typeof messages[0] === "string") errors[field] = messages[0];
  }
  return errors;
}

/**
 * Previews working days and available leave without deciding eligibility. The supplied year is a
 * fallback until a start date is entered. Back leaves the form; successful submission reports the
 * saved year.
 */
export function LeaveForm({ year, back, submitted }: {
  year: number;
  back: () => void;
  submitted: (year: number) => void;
}) {
  const [type, setType] = useState("");
  const [revision, setRevision] = useState(0);
  const { expireSession, notify, pending } = useAuth();
  const [errors, setErrors] = useState<Errors>({});
  const [dates, setDates] = useState({ startDate: "", endDate: "" });
  const selectedYear = dates.startDate ? Number(dates.startDate.slice(0, 4)) : year;
  // Two small annual snapshots keep browsing independent from the selected balance year.
  const calendars: Record<number, ReturnType<typeof useHolidays>> = {
    [allocationYears[0]]: useHolidays(allocationYears[0]),
    [allocationYears[1]]: useHolidays(allocationYears[1]),
  };
  const calendar = calendars[selectedYear];
  const [today, setToday] = useState(() => todayInMauritius());
  useEffect(() => {
    // Reassess open forms across midnight and after a suspended tab becomes visible.
    const update = () => setToday(todayInMauritius());
    const timer = setInterval(update, 30000);
    document.addEventListener("visibilitychange", update);
    return () => {
      clearInterval(timer);
      document.removeEventListener("visibilitychange", update);
    };
  }, []);

  /** Use the same validation order for the preview and the actual fields read on submission. */
  function checkDates(start: string, end: string) {
    const year = Number(start.slice(0, 4));
    if (!allocationYears.includes(year)) return assessDates(start, end, "unsupported");
    return assessDates(start, end, year === selectedYear ? calendar.rows : undefined);
  }

  const preview = checkDates(dates.startDate, dates.endDate);
  const relevant = preview.days === null || !calendar.rows ? [] : [...calendar.rows].filter(
    ([date]) => date >= dates.startDate && date <= dates.endDate,
  );
  const [failure, setFailure] = useState("");
  const [saving, setSaving] = useState(false);
  const [uncertain, setUncertain] = useState(false);
  const form = useRef<HTMLFormElement>(null);

  const [attempt, setAttempt] = useState(0);
  useEffect(() => {
    // Wait for the error markup and enabled controls before moving focus after a submission attempt.
    if (!saving && attempt) {
      form.current?.querySelector<HTMLElement>('[aria-invalid="true"], [role="alert"]')?.focus();
    }
  }, [attempt, saving]);

  /**
   * Rechecks the current form values before sending only category and dates. Blocks duplicate
   * attempts while saving or while the previous outcome is unknown.
   */
  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (saving || pending || uncertain) return;
    const fields = new FormData(event.currentTarget);
    const leaveTypeCode = fields.get("leaveTypeCode");
    const { startDate, endDate } = dates;
    const invalid = checkDates(startDate, endDate).errors;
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
      notify(`${saved.leaveTypeCode} leave submitted. Request #${saved.id} is ${saved.status} for ${duration(saved.daysTaken)}.`);
      submitted(Number(saved.startDate.slice(0, 4)));
    } catch (cause) {
      if (!form.current) return;
      const status = cause instanceof ApiError ? cause.status : null;
      if (status === 401) return expireSession();
      if (status === 403) setFailure("Access denied. Check your account and site address.");
      else if (status === 409) {
        setErrors({ startDate: "These dates overlap a pending or approved request. Choose another range." });
      } else if (cause instanceof ApiError && status === 400) {
        const issues = await validationErrors(cause.validation);
        // Server validation may reflect a newer balance than the preview. Remount the snapshot to fetch it again.
        setRevision(value => value + 1);
        setErrors(issues);
        if (!Object.keys(issues).length) setFailure("Check your leave type and dates and try again.");
      } else {
        // A lost response may hide a committed reservation. Direct the employee to history rather than retrying.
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
        Choose dates in the same calendar year, starting today or later in Mauritius. Include at least one working day.
        Weekends and Mauritian public holidays are excluded.
      </p>
      <fieldset disabled={saving || uncertain || pending} className="grid min-w-0 gap-5 text-sm sm:grid-cols-2">
        <div className="space-y-2 sm:col-span-2">
          <label htmlFor="leaveTypeCode" className="font-medium">Leave type</label>
          <select id="leaveTypeCode" name="leaveTypeCode" required defaultValue=""
            aria-invalid={!!errors.leaveTypeCode} aria-describedby={errors.leaveTypeCode ? "type-error" : undefined}
            onChange={event => {
              setType(event.currentTarget.value);
              setErrors({ ...errors, leaveTypeCode: undefined });
            }}
            className="h-11 w-full rounded-lg border border-neutral-500 bg-background px-3 focus-visible:outline-2 focus-visible:outline-teal-800 aria-invalid:border-destructive">
            <option value="">Select a leave type</option>
            <option>Annual</option>
            <option>Sick</option>
          </select>
          {errors.leaveTypeCode && <p id="type-error" role="alert" className="text-destructive">{errors.leaveTypeCode}</p>}
        </div>
        <LeaveDatePicker dates={dates} today={today} calendars={calendars}
          change={next => { setDates(next); setErrors({}); }}
          error={errors.startDate ?? errors.endDate} />
        <output htmlFor="dates" className="font-medium sm:col-span-2">
          {errors.startDate || errors.endDate ? null
            : !dates.startDate || !dates.endDate ? "Select both dates to estimate working days."
            : preview.days ? `Estimated duration: ${duration(preview.days)}.`
            : preview.errors.startDate ?? preview.errors.endDate}
        </output>
        {relevant.length > 0 && (
          <ul aria-label="Public holidays in this period" className="space-y-1 text-muted-foreground sm:col-span-2">
            {relevant.map(([date, holiday]) => (
              <li key={date}>
                <time dateTime={date}>{date}</time> — {holiday.name}
                {holiday.provisional && " (provisional date, subject to confirmation)"}
                {isWeekend(new Date(date)) && " (already excluded as a weekend)"}
              </li>
            ))}
          </ul>
        )}
        {calendar.supported && !calendar.rows && (
          <div className="space-y-2 sm:col-span-2">
            <p role={calendar.failed ? "alert" : "status"}>
              {calendar.failed ? "Could not load public holidays." : "Loading public holidays…"} Estimates are unavailable.
              You can still submit. The server will calculate the duration and check availability.
            </p>
            {calendar.failed && <Button variant="outline" type="button" onClick={calendar.retry}>Retry holidays</Button>}
          </div>
        )}
      </fieldset>
      <LeaveBalances key={revision} type={type} days={preview.days || null} year={selectedYear} />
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
