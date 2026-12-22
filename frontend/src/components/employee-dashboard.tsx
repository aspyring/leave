"use client";

import { useEffect, useState } from "react";
import { ArrowLeft, Plus, RefreshCw } from "lucide-react";
import { EmptyList, focusHeading, RequestList } from "@/components/request-list";
import { RequestDetails } from "@/components/request-details";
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

/** The year selector only affects balances, never the employee's complete history. */
const statuses = ["All", "Pending", "Approved", "Rejected", "Cancelled"] as const;
type Filter = typeof statuses[number];

/**
 * A null identifier selects history. A detail view uses the saved start year for balances and
 * offers cancellation only on a fresh Pending snapshot.
 */
function SavedRequests({ id, open, finish, message, filter, setFilter }: {
  filter: Filter;
  setFilter: (status: Filter) => void;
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
  if (Array.isArray(data)) {
    if (!data.length) return <EmptyList>No requests yet</EmptyList>;
    const visible = data.filter(row => filter === "All" || row.status === filter);
    return <>
      <label className="flex flex-wrap items-center gap-3 text-sm font-medium">
        Request status
        <select className="control" data-filtered={filter !== "All"} value={filter} onChange={event => setFilter(event.target.value as Filter)}>
          {statuses.map(value => <option key={value}>{value}</option>)}
        </select>
      </label>
      {visible.length ? <RequestList rows={visible} open={open} /> :
        <EmptyList>No {filter.toLowerCase()} requests</EmptyList>}
    </>;
  }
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


/**
 * Coordinates history, detail and submission. Initially selects the Mauritius year if supported,
 * otherwise the last allocation year. A saved submission selects its own year.
 */
export function EmployeeDashboard() {
  const [year, setYear] = useState(() => {
    const current = Number(todayInMauritius().slice(0, 4));
    return allocationYears.includes(current) ? current : allocationYears[allocationYears.length - 1];
  });
  const [filter, setFilter] = useState<Filter>("All");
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
    <section className={id === "new" ? "max-w-3xl space-y-5 border-t pt-6" : "space-y-5 border-t pt-6"}>
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h2 key={`${id}:${revision}`} tabIndex={-1} ref={focusHeading}
          className="view-title">
          {id === null ? "My requests" : id === "new" ? "New leave request" : `Request #${id}`}
        </h2>
        {id !== "new" && (
          <div className="flex flex-wrap items-center gap-2">
            <Button variant="ghost" onClick={() => setRevision(value => value + 1)}>
              <RefreshCw aria-hidden /> Refresh
            </Button>
            {id === null ? (
              <Button className="h-11 px-4" onClick={() => setId("new")}>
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
              className="control">
              {allocationYears.map(value => <option key={value}>{value}</option>)}
            </select>
          </label>
          <LeaveBalances key={revision} year={year} />
        </div>
      )}
      {id === "new"
        ? <LeaveForm year={year} back={() => setId(null)} submitted={savedYear => {
            setYear(savedYear);
            setFilter("All");
            setId(null);
          }} />
        : <SavedRequests filter={filter} setFilter={setFilter} key={`${id}:${revision}`} id={id} open={setId} finish={finish} message={message} />}
    </section>
  );
}
