import { CalendarDays, HeartPulse } from "lucide-react";
import { useEffect, useRef, useState } from "react";
import { useAuth } from "@/components/auth-provider";
import { Button } from "@/components/ui/button";
import { duration } from "@/components/request-details";
import { ApiError } from "@/lib/api";
import { allocationYears, type Balance } from "@/lib/balances";
import { getBalances } from "@/lib/employee";

/**
 * The year selects the snapshot. An optional category narrows the display and a supplied duration
 * enables a preview.
 */
type Props = { year: number; type?: string; days?: number | null };

/** Avoids querying unsupported years and isolates each account, year and retry in a fresh view. */
export function LeaveBalances(props: Props) {
  const { user } = useAuth();
  const region = useRef<HTMLDivElement>(null);
  const [retry, setRetry] = useState(0);
  if (!allocationYears.includes(props.year)) {
    return <p role="status" className="text-sm">Leave is only allocated for 2026 and 2027.</p>;
  }

  // Remount on a change of owner or year, so an old amount cannot appear under a new heading.
  // The retry button disappears during the read. Keep its replacement in the same focus context.
  return (
    <div tabIndex={-1} ref={region} role="group" aria-label={`Balances for ${props.year}`}>
      <BalanceSnapshot key={`${user?.id}:${props.year}:${retry}`} {...props} retry={() => {
        region.current?.focus();
        setRetry(n => n + 1);
      }} />
    </div>
  );
}

/**
 * Displays validated server totals or an explicit loading or retry state. A projected remainder
 * uses the last read only and cannot guarantee a reservation.
 */
function BalanceSnapshot({ year, type, days, retry }: Props & { retry: () => void }) {
  const { expireSession } = useAuth();
  const [rows, setRows] = useState<Balance[]>();
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    const controller = new AbortController();
    const { signal } = controller;
    getBalances(year, signal).then(result => {
      if (!signal.aborted) setRows(result);
    }).catch(error => {
      if (signal.aborted) return;
      if (error instanceof ApiError && error.status === 401) return expireSession();
      setFailed(true);
    });
    return () => controller.abort();
  }, [year, expireSession]);

  if (failed) return (
    <div className="flex flex-wrap items-center gap-2 text-sm">
      <p role="alert">Could not load your balances for {year}.</p>
      <Button type="button" variant="outline" onClick={retry}>Retry balances</Button>
    </div>
  );
  if (!rows) return <p role="status" className="text-sm">Loading balances for {year}…</p>;

  const selected = rows.find(row => row.leaveTypeCode === type);
  return (
    <section aria-label={`Leave balances for ${year}`} className="space-y-2 text-sm">
      <div className={selected ? "" : "grid gap-3 sm:grid-cols-2"}>
        {(selected ? [selected] : rows).map(row => (
          <div key={row.leaveTypeCode} className="flex flex-wrap items-baseline gap-x-3 gap-y-1 rounded-xl border border-balance-border bg-balance p-4">
            <p className="flex w-full items-center gap-2 font-medium text-detail">
              {row.leaveTypeCode === "Annual"
                ? <CalendarDays aria-hidden className="size-4 text-primary" />
                : <HeartPulse aria-hidden className="size-4 text-primary" />}
              {row.leaveTypeCode} leave · {year}
            </p>
            <p className="text-xl font-semibold tabular-nums text-primary">{duration(row.remainingDays)} available</p>
            <p className="text-muted-foreground">of {row.allocatedDays} allocated</p>
          </div>
        ))}
      </div>
      <p className="text-muted-foreground">Pending requests reserve days.</p>
      {selected && days != null && (
        <p role="status" className={days > selected.remainingDays ? "font-medium text-destructive" : "font-medium text-primary"}>
          {days > selected.remainingDays
            ? "Not enough leave available. Choose fewer days or refresh."
            : `Estimated balance after submission: ${duration(selected.remainingDays - days)}.`}
        </p>
      )}
    </section>
  );
}
