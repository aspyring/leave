"use client";

import { useRef, useState, type ComponentProps } from "react";
import { CalendarDays } from "lucide-react";
import type { DateRange } from "react-day-picker";
import { Calendar, CalendarDayButton } from "@/components/ui/calendar";
import { Popover, PopoverContent, PopoverTrigger } from "@/components/ui/popover";
import { Button } from "@/components/ui/button";
import { occupied, type Occupancy } from "@/lib/leave-availability";
import { allocationYears } from "@/lib/balances";
import { calendarDate, calendarKey, displayDate } from "@/lib/calendar-date";
import { isWeekend, type HolidayCalendar } from "@/lib/working-days";

/** Match the visible numeral rather than an English ordinal such as "1st" for voice input. */
const dayLabel = new Intl.DateTimeFormat("en-GB", { dateStyle: "full", timeZone: "Indian/Mauritius" });

/** Selection stays date-only; an empty end means the range is not complete. */
export type Dates = { startDate: string; endDate: string };

/** Each displayed year has its own validated snapshot and retry action. */
type CalendarState = { rows?: HolidayCalendar; failed: boolean; retry: () => void };

/** Keeps browsing independent from the request dates used for the balance preview. */
type PickerProps = {
  dates: Dates;
  half: boolean;
  requests?: Occupancy[];
  change: (dates: Dates) => void;
  today: string;
  calendars: Record<number, CalendarState>;
  error?: string;
};

/** Preserve DayPicker's focus and selection handling while adding non-colour day markers. */
function MarkedDay({ modifiers, children, ...props }: ComponentProps<typeof CalendarDayButton>) {
  return (
    <CalendarDayButton {...props} modifiers={modifiers}>
      <span className={modifiers.disabled ? "line-through" : modifiers.weekend ? "underline decoration-dotted underline-offset-4" : undefined}>
        {children}
      </span>
      {(modifiers.am || modifiers.pm || modifiers.booked) && (
        <small aria-hidden className="absolute bottom-0.5 rounded-sm bg-accent px-0.5 text-[10px] font-bold leading-none text-primary">
          {modifiers.booked ? "×" : modifiers.am ? " AM" : " PM"}
        </small>
      )}
      {modifiers.holiday && <small aria-hidden className="absolute right-0.5 top-0.5 text-[10px] font-bold rounded-sm bg-pending text-pending-foreground">
        ◆{modifiers.provisional && "*"}
      </small>}
    </CalendarDayButton>
  );
}

/**
 * Select inclusive dates in Mauritius. Non-working endpoints remain valid for full-day ranges.
 * Selection updates the preview immediately; only Done or explicit dismissal closes the popover.
 */
export function LeaveDatePicker({ dates, change, today, calendars, error, half, requests }: PickerProps) {
  const summaryRef = useRef<HTMLParagraphElement>(null);
  const [open, setOpen] = useState(false);
  // Keep navigation inside the allocation window even after the final supported year.
  const lastMonth = allocationYears[allocationYears.length - 1] + "-12";
  const initialMonth = today.slice(0, 7) > lastMonth ? lastMonth : today.slice(0, 7);
  const [month, setMonth] = useState(initialMonth);
  const calendar = calendars[Number(month.slice(0, 4))];
  const { startDate, endDate } = dates;
  const from = startDate ? calendarDate(startDate) : undefined;
  const to = endDate ? calendarDate(endDate) : undefined;
  const summary = startDate ? displayDate(startDate) + (endDate === startDate ? "" :
    endDate ? " – " + displayDate(endDate) : " – Choose end date") : "Choose dates";
  // Explain which half remains free without selecting it on the employee's behalf.
  const taken = half && startDate ? occupied(requests, startDate, startDate) : null;
  const holidays = [...(calendar?.rows ?? [])].filter(([date]) => date.startsWith(month));

  /** Use the date's own year even when navigating at the December/January boundary. */
  function holiday(date: Date) {
    const key = calendarKey(date);
    return calendars[Number(key.slice(0, 4))]?.rows?.get(key);
  }

  /** An occupied half blocks a full day but leaves its opposite selectable. */
  function booking(date: Date) {
    const key = calendarKey(date);
    return occupied(requests, key, key);
  }

  return (
    <div className="min-w-0 space-y-2 sm:col-span-2">
      <span id="dates-label" className="block font-medium">{half ? "Leave date" : "Leave dates"}</span>
      <Popover open={open} onOpenChange={next => {
        if (next) setMonth(startDate ? startDate.slice(0, 7) : initialMonth);
        setOpen(next);
      }}>
        <PopoverTrigger render={<Button id="dates" type="button" variant="outline"
          aria-labelledby="dates-label dates-value" aria-invalid={!!error} aria-describedby={error ? "dates-error" : undefined}
          className="h-auto min-h-11 w-full justify-start border-input px-3 text-left font-normal whitespace-normal" />}>
          <CalendarDays aria-hidden className="text-primary" /><span id="dates-value">{summary}</span>
        </PopoverTrigger>
        <PopoverContent align="start" aria-label="Choose leave dates" initialFocus={false}
          className="max-h-[min(90dvh,var(--available-height))] w-[min(24rem,92vw)] gap-2 overflow-y-auto p-3">
          <Calendar
            {...(half ? {
              mode: "single" as const, selected: from,
              onSelect: (date: Date | undefined) => {
                const key = date ? calendarKey(date) : "";
                change({ startDate: key, endDate: key });
              },
            } : {
              // Disabled endpoints do not validate the interior. The form checks the whole range.
              mode: "range" as const, resetOnSelect: true, excludeDisabled: false,
              selected: from ? { from, to } : undefined,
              onSelect: (range: DateRange | undefined) => {
                change({ startDate: range?.from ? calendarKey(range.from) : "", endDate: range?.to ? calendarKey(range.to) : "" });
              },
            })}
            timeZone="Indian/Mauritius" weekStartsOn={1} today={calendarDate(today)}
            month={calendarDate(month + "-01")} onMonthChange={date => setMonth(calendarKey(date).slice(0, 7))}
            startMonth={calendarDate(allocationYears[0] + "-01-01")}
            endMonth={calendarDate(lastMonth + "-01")}
            showOutsideDays={false} captionLayout="dropdown" navLayout="after" autoFocus
            disabled={date => {
              const booked = booking(date);
              return calendarKey(date) < today || (half
                ? booked === "FullDay" || !!holiday(date) || isWeekend(new Date(calendarKey(date)))
                : !!booked);
            }}
            className="w-full p-0 [--cell-size:min(2.75rem,10vw)] [&_select:focus-visible]:opacity-100 [&_select:focus-visible]:outline-2"
            classNames={{
              week: "mt-1 flex w-full",
              disabled: "text-unavailable",
              today: "rounded-md ring-1 ring-primary",
            }}
            components={{ DayButton: MarkedDay }}
            modifiers={{
              am: date => booking(date) === "Morning",
              pm: date => booking(date) === "Afternoon",
              booked: date => booking(date) === "FullDay",
              weekend: { dayOfWeek: [0, 6] },
              holiday: date => !!holiday(date),
              provisional: date => !!holiday(date)?.provisional,
            }}
            modifiersClassNames={{ weekend: "bg-muted", holiday: "bg-pending" }}
            labels={{ labelDayButton: (date, flags) => {
              const entry = holiday(date);
              // Match the visible number and period for voice control. Keep the full date and
              // spell out the booking so "7 AM" cannot be mistaken for an appointment time.
              const number = Number(calendarKey(date).slice(-2));
              const marker = flags.am ? `${number}, AM (morning booked)`
                : flags.pm ? `${number}, PM (afternoon booked)` : null;
              return [marker, flags.today && "Today", dayLabel.format(date), flags.selected && "selected",
                flags.weekend && "weekend", entry?.name, entry?.provisional && "provisional date",
                flags.booked && "fully booked", !requests && "bookings unknown",
                !calendar?.rows && "holidays unknown"].filter(Boolean).join(", ");
            } }}
          />
          <div className="space-y-1.5 border-t pt-2 text-[0.8125rem] leading-5 text-muted-foreground">
            <p className="flex flex-wrap items-center gap-x-3 gap-y-1">
              <span className="rounded bg-pending px-1.5 font-medium text-pending-foreground">◆ Holiday</span>
              <span>* Provisional</span>
              <span className="underline decoration-dotted underline-offset-4">Weekend</span>
            </p>
            {requests ? <p><strong className="text-primary">AM / PM</strong> booked · <strong className="text-detail">×</strong> Fully booked</p>
              : <p>Bookings unavailable.</p>}
            {calendar?.rows ? <ul aria-label="Holidays this month" className="space-y-0.5">
              {!holidays.length && <li>No holidays this month.</li>}
              {holidays.map(([date, entry]) => <li key={date} className="flex gap-2">
                <time dateTime={date} className="w-5 shrink-0 text-right font-semibold tabular-nums text-detail">{Number(date.slice(-2))}</time>
                <span>{entry.name}{entry.provisional && " (provisional)"}</span>
              </li>)}
            </ul> : calendar?.failed ? <p role="alert">Holidays unavailable. <Button type="button" variant="outline" onClick={() => {
                summaryRef.current?.focus();
                calendar.retry();
              }}>Retry holidays</Button></p>
              : <p role="status">Loading holidays…</p>}
          </div>
          <p ref={summaryRef} tabIndex={-1} role="status" className="rounded-lg bg-accent px-3 py-2 text-sm font-semibold text-primary">
            {summary}
            {taken === "Morning" && " · Morning booked"}
            {taken === "Afternoon" && " · Afternoon booked"}
          </p>
          <div className="flex flex-wrap justify-between gap-2">
            <Button type="button" className="h-10 text-detail" variant="ghost" onClick={() => change({ startDate: "", endDate: "" })}>Clear dates</Button>
            <Button type="button" className="h-10 px-4" onClick={() => {
              // Keep this button mounted and the popover open when completing a one-day range.
              if (startDate && !endDate) change({ startDate, endDate: startDate });
              else setOpen(false);
            }}>{startDate && !endDate ? "Use this day" : "Done"}</Button>
          </div>
        </PopoverContent>
      </Popover>
      {error && <p id="dates-error" role="alert" className="text-destructive">{error}</p>}
    </div>
  );
}
