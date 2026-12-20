"use client";

import { useEffect, useState } from "react";
import { ArrowLeft, CalendarDays, ChevronRight, Plus, RefreshCw } from "lucide-react";
import { Dates, duration, RequestDetails, Status } from "@/components/request-details";
import { LeaveForm } from "@/components/leave-form";
import { LeaveBalances } from "@/components/leave-balances";
import { allocationYears } from "@/lib/balances";
import { todayInMauritius } from "@/lib/working-days";
import { CancellationDialog } from "@/components/cancellation-dialog";
import { useAuth } from "@/components/auth-provider";
import { Button } from "@/components/ui/button";
import { ApiError } from "@/lib/api";
import { getRequest, listRequests } from "@/lib/employee";
import type { LeaveRequest } from "@/lib/leave";

/**
 * Shows the returned history or an explicit empty state. Each keyboard-accessible row opens a
 * fresh read by identifier.
 */
function RequestList({ rows, open }: { rows: LeaveRequest[]; open: (id: number) => void }) {
  if (!rows.length) return (
    <div className="rounded-xl border border-dashed bg-teal-50/40 px-4 py-12 text-center">
      <CalendarDays aria-hidden className="mx-auto mb-3 size-8 text-teal-800" />
      <p className="font-medium">No requests yet</p>
      <p className="mt-1 text-sm text-muted-foreground">Your submitted leave requests will appear here.</p>
    </div>
  );

  return (
    <ul className="divide-y rounded-xl border">
      {rows.map(row => (
        <li key={row.id}>
          <button type="button" onClick={() => open(row.id)}
            className="grid w-full grid-cols-[1fr_auto_auto] items-center gap-x-3 gap-y-1 rounded-xl p-4 text-left hover:bg-teal-50 focus-visible:outline-2 focus-visible:outline-teal-800 sm:grid-cols-[1fr_9rem_6rem_auto]">
            <span className="grid gap-1">
              <span className="font-medium">{row.leaveTypeCode} leave</span>
              <Dates {...row} />
            </span>
            <span className="col-span-full row-start-2 text-sm text-muted-foreground sm:col-span-1 sm:row-auto">
              {duration(row.daysTaken)}
            </span>
            <span className="justify-self-end"><Status {...row} /></span>
            <ChevronRight aria-hidden className="size-4 text-teal-900" />
          </button>
        </li>
      ))}
    </ul>
  );
}

/**
 * A null identifier selects history. A detail view uses the saved start year for balances and
 * offers cancellation only on a fresh Pending snapshot.
 */
function SavedRequests({ id, open, finish, message }: {
  id: number | null;
  open: (id: number) => void;
  finish: (message?: string) => void;
  message?: string;
}) {
  const { expireSession } = useAuth();
  const [data, setData] = useState<LeaveRequest[] | LeaveRequest | null>(null);
  const [error, setError] = useState("");

  useEffect(() => {
    const controller = new AbortController();
    const { signal } = controller;
    /** Discards obsolete successes and errors, including a late 401 after the view was replaced. */
    async function load() {
      try {
        const result = id === null ? await listRequests(signal) : await getRequest(id, signal);
        if (!signal.aborted) setData(result);
      } catch (cause) {
        if (signal.aborted) return;
        const status = cause instanceof ApiError ? cause.status : null;
        if (status === 401) return expireSession();
        if (status === 404) setError("This request is unavailable. Return to My requests.");
        else if (status === 403) setError("Access denied. Check your account and site address.");
        else setError("Could not load your leave data. Check your connection and refresh.");
      }
    }
    void load();
    return () => controller.abort();
  }, [expireSession, id]);

  if (error) return <p role="alert" className="text-sm text-destructive">{error}</p>;
  if (!data) return <p role="status">Loading leave data…</p>;
  if (Array.isArray(data)) return <RequestList rows={data} open={open} />;
  return (
    <>
      {message && data.status !== "Pending" && (
        <p role="status">
          {data.status === "Cancelled"
            ? "The saved request is Cancelled. No further action is needed."
            : `This request is already ${data.status.toLowerCase()} and can’t be cancelled.`}
        </p>
      )}
      <RequestDetails request={data} />
      <LeaveBalances year={Number(data.startDate.slice(0, 4))} type={data.leaveTypeCode} />
      {data.status === "Pending" && (
        <div className="flex justify-end">
          <CancellationDialog request={data} finish={finish} />
        </div>
      )}
    </>
  );
}

/** Moves focus to the replacement heading without adding another stop to the tab order. */
function focusHeading(node: HTMLHeadingElement | null) {
  node?.focus();
}

/**
 * Coordinates history, detail and submission. Initially selects the Mauritius year if supported,
 * otherwise the last allocation year. A saved submission selects its own year.
 */
export function EmployeeDashboard() {
  const [year, setYear] = useState(() => {
    const current = Number(todayInMauritius().slice(0, 4));
    return allocationYears.includes(current) ? current : allocationYears[allocationYears.length - 1];
  });
  const [id, setId] = useState<number | "new" | null>(null);
  const [revision, setRevision] = useState(0);
  const [message, setMessage] = useState<string>();

  /**
   * Reloads detail and availability after a cancellation attempt, carrying any failure message into
   * the new view.
   */
  function finish(failure?: string) {
    // Unmount the old confirmation. Only a fresh Pending read can enable another attempt.
    setMessage(failure);
    setRevision(value => value + 1);
  }

  return (
    <section className="space-y-5 border-t pt-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h2 key={`${id}:${revision}`} tabIndex={-1} ref={focusHeading}
          className="text-2xl font-semibold tracking-tight outline-none">
          {id === null ? "My requests" : id === "new" ? "New request" : `Request #${id}`}
        </h2>
        {id !== "new" && (
          <div className="flex flex-wrap items-center gap-2">
            <Button variant="ghost" onClick={() => setRevision(value => value + 1)}>
              <RefreshCw aria-hidden /> Refresh
            </Button>
            {id === null ? (
              <Button className="h-11 bg-teal-900 px-4 hover:bg-teal-950" onClick={() => setId("new")}>
                <Plus aria-hidden /> New request
              </Button>
            ) : (
              <Button variant="outline" onClick={() => { setMessage(undefined); setId(null); }}>
                <ArrowLeft aria-hidden /> My requests
              </Button>
            )}
          </div>
        )}
      </div>
      {message && <p role="alert" className="text-sm text-destructive">{message}</p>}
      {id === null && (
        <div className="space-y-3">
          <label className="flex items-center gap-3 text-sm font-medium">
            Leave balances for
            <select value={year} onChange={event => setYear(Number(event.currentTarget.value))}
              className="h-10 rounded-lg border border-neutral-500 bg-background px-3 focus-visible:outline-2 focus-visible:outline-teal-800">
              {allocationYears.map(value => <option key={value}>{value}</option>)}
            </select>
          </label>
          <LeaveBalances key={revision} year={year} />
        </div>
      )}
      {id === "new"
        ? <LeaveForm year={year} back={() => setId(null)} submitted={savedYear => {
            setYear(savedYear);
            setId(null);
          }} />
        : <SavedRequests key={`${id}:${revision}`} id={id} open={setId} finish={finish} message={message} />}
    </section>
  );
}
