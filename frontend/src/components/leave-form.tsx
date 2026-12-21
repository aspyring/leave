"use client";

import { useEffect, useRef, useState, type FormEvent } from "react";
import { ArrowLeft, LoaderCircle } from "lucide-react";
import { useAuth } from "@/components/auth-provider";
import { Button } from "@/components/ui/button";
import { LeaveDatePicker } from "@/components/leave-date-picker";
import { ApiError } from "@/lib/api";
import { allocationYears } from "@/lib/balances";
import { getHolidays, listRequests, submitRequest } from "@/lib/employee";
import { LeaveBalances } from "@/components/leave-balances";
import { duration } from "@/components/request-details";
import { assessDates, isWeekend, todayInMauritius, type HolidayCalendar } from "@/lib/working-days";
import { periodLabels, type DayPart, type LeaveInput } from "@/lib/leave";
import { conflicts, occupied, type Occupancy } from "@/lib/leave-availability";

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
  for (const field of ["leaveTypeCode", "startDate", "endDate", "dayPart"] as const) {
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
  const { user, expireSession, notify, pending } = useAuth();
  const [failure, setFailure] = useState("");
  const [errors, setErrors] = useState<Errors>({});
  const [dates, setDates] = useState({ startDate: "", endDate: "" });
  const [half, setHalf] = useState(false);
  const [period, setPeriod] = useState<Exclude<DayPart, "FullDay"> | "">("");
  // Key owner data by both identity and refresh attempt so old responses cannot mark a new form.
  const [availability, setAvailability] = useState<{ key: string; rows: Occupancy[] | null }>();
  const key = user?.id + ":" + revision;
  const requests = availability?.key === key ? availability.rows : undefined;
  useEffect(() => {
    const controller = new AbortController();
    const { signal } = controller;
    listRequests(signal).then(rows => {
      if (!signal.aborted) setAvailability({ key, rows });
    }).catch(error => {
      if (signal.aborted) return;
      if (error instanceof ApiError && error.status === 401) return expireSession();
      setAvailability({ key, rows: null });
    });
    return () => controller.abort();
  }, [key, expireSession]);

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

  const { startDate, endDate } = dates;
  const booked = endDate ? occupied(requests ?? undefined, startDate, endDate) : undefined;
  const preview = checkDates(startDate, endDate);
  const nonWorking = !!startDate && (isWeekend(new Date(startDate)) || calendar.rows?.has(startDate));
  const blocked = half ? booked === "FullDay" : !!booked;
  const conflict = blocked ? "These dates overlap a pending or approved request. Choose another date or range." : undefined;
  const dateError = half && nonWorking ? "Choose a working day for half-day leave." :
    conflict ?? (startDate && endDate ? preview.errors.startDate ?? preview.errors.endDate : undefined);
  // Never silently move a date or substitute the opposite period after a refresh.
  if (period && (dateError || conflicts(booked, period))) setPeriod("");
  const estimate = !dateError && preview.days ? (half ? (period ? 0.5 : null) : preview.days) : null;

  /** Preserve only a compatible single date. No hidden end date or period survives a mode change. */
  function switchMode(nextHalf: boolean) {
    setHalf(nextHalf);
    setPeriod("");
    setErrors({});
    setFailure("");
    if (startDate !== endDate || startDate < today || (nextHalf ? nonWorking || booked === "FullDay" : booked)) {
      setDates({ startDate: "", endDate: "" });
    }
  }

  const relevant = preview.days === null || !calendar.rows ? [] : [...calendar.rows].filter(
    ([date]) => date >= dates.startDate && date <= dates.endDate,
  );
  const [saving, setSaving] = useState(false);
  const [uncertain, setUncertain] = useState(false);
  const form = useRef<HTMLFormElement>(null);

  const [attempt, setAttempt] = useState(0);
  useEffect(() => {
    // Wait for the error markup and enabled controls before moving focus after a submission attempt.
    if (!saving && attempt) {
      form.current?.querySelector<HTMLElement>('[aria-invalid="true"], [data-invalid="true"]:enabled, [role="alert"]')?.focus();
    }
  }, [attempt, saving]);

  /**
   * Rechecks the current form values before sending only category, dates and period. Blocks duplicate
   * attempts while saving or while the previous outcome is unknown.
   */
  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (saving || pending || uncertain) return;
    const fields = new FormData(event.currentTarget);
    const leaveTypeCode = fields.get("leaveTypeCode");
    const invalid: Errors = { ...checkDates(startDate, endDate).errors };
    if (dateError) invalid.startDate = dateError;
    const dayPart = half ? period : "FullDay";
    if (!dayPart && !invalid.startDate && !invalid.endDate) invalid.dayPart = "Select Morning or Afternoon.";
    setAttempt(count => count + 1);
    setFailure("");
    if (leaveTypeCode !== "Annual" && leaveTypeCode !== "Sick") {
      setErrors({ ...invalid, leaveTypeCode: "Select a leave type." });
      return;
    }
    setErrors(invalid);
    if (!dayPart || Object.keys(invalid).length) return;

    setSaving(true);
    try {
      const saved = await submitRequest({ leaveTypeCode, startDate, endDate, dayPart });
      if (!form.current) return;
      notify(`${saved.leaveTypeCode} leave submitted: ${periodLabels[saved.dayPart]}. Request #${saved.id} is ${saved.status} for ${duration(saved.daysTaken)}.`);
      submitted(Number(saved.startDate.slice(0, 4)));
    } catch (cause) {
      if (!form.current) return;
      const status = cause instanceof ApiError ? cause.status : null;
      if (status === 401) return expireSession();
      if (status === 403) setFailure("Access denied. Check your account and site address.");
      else if (status === 409) {
        setRevision(value => value + 1);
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
        <fieldset className="space-y-2 sm:col-span-2">
          <legend className="font-medium">Leave duration</legend>
          <div className="flex gap-6">
            {["Full day", "Half day"].map((label, index) => (
              <label key={label} className="flex min-h-9 items-center gap-2">
                <input type="radio" name="duration" className="size-4 accent-teal-900"
                  checked={half === (index === 1)} onChange={() => switchMode(index === 1)} />{label}
              </label>
            ))}
          </div>
        </fieldset>
        <LeaveDatePicker dates={dates} today={today} calendars={calendars} half={half} requests={requests ?? undefined}
          change={next => { setDates(next); setPeriod(""); setErrors({}); setFailure(""); }}
          error={dateError ?? errors.startDate ?? errors.endDate} />
        {half && (
          <fieldset className="space-y-2 sm:col-span-2">
            <legend className="font-medium">Period</legend>
            <div className="flex flex-wrap gap-x-6 gap-y-1">
              {(["Morning", "Afternoon"] as const).map(part => (
                <label key={part} className="flex min-h-9 items-center gap-2">
                  <input type="radio" name="period" className="size-4 accent-teal-900" required
                    data-invalid={!!errors.dayPart} aria-describedby={errors.dayPart ? "period-error" : undefined}
                    disabled={!startDate || !!dateError || conflicts(booked, part)} checked={period === part}
                    onChange={() => { setPeriod(part); setErrors({}); }} />
                  {periodLabels[part]}{conflicts(booked, part) && " — booked"}
                </label>
              ))}
            </div>
            {errors.dayPart && <p id="period-error" role="alert" className="text-destructive">{errors.dayPart}</p>}
          </fieldset>
        )}
        <div className="flex flex-wrap items-center justify-between gap-2 sm:col-span-2">
          <p role="status" className="text-muted-foreground">{requests ? "Bookings are checked again on submission."
            : requests === null ? "Could not load bookings. The server will check on submission." : "Loading bookings…"}</p>
          <Button type="button" variant="outline" onClick={() => {
            setRevision(value => value + 1);
            setErrors({});
          }}>Refresh availability</Button>
        </div>
        <output htmlFor="dates" className="font-medium sm:col-span-2">
          {estimate ? `Estimated duration: ${duration(estimate)}.`
            : !startDate ? "Choose a date to begin." : !endDate ? "Choose an end date or use the same day."
            : half && !period && !dateError ? "Select a period." : null}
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
      <LeaveBalances key={revision} type={type} days={estimate} year={selectedYear} />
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
