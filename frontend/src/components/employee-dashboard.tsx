"use client";

import { useEffect, useState } from "react";
import { ArrowLeft, CalendarDays, ChevronRight, Plus, RefreshCw } from "lucide-react";
import { LeaveForm } from "@/components/leave-form";
import { useAuth } from "@/components/auth-provider";
import { Button } from "@/components/ui/button";
import { ApiError } from "@/lib/api";
import { getRequest, listRequests } from "@/lib/employee";
import type { LeaveRequest } from "@/lib/leave";

const statusStyles = {
  Pending: "bg-amber-100 text-amber-950",
  Approved: "bg-emerald-100 text-emerald-900",
  Rejected: "bg-rose-100 text-rose-900",
  Cancelled: "bg-slate-100 text-slate-800",
};

const timestamp = new Intl.DateTimeFormat("en-GB", {
  timeZone: "Indian/Mauritius", dateStyle: "medium", timeStyle: "short",
});

function Dates({ startDate, endDate }: LeaveRequest) {
  return (
    <span className="text-sm tabular-nums">
      <time>{startDate}</time>
      {startDate !== endDate && <> to <time>{endDate}</time></>}
    </span>
  );
}

function Status({ status }: LeaveRequest) {
  return (
    <span className={`rounded-full px-3 py-1 text-xs font-semibold ${statusStyles[status]}`}>
      {status}
    </span>
  );
}

function duration(days: number) {
  return `${days} working ${days === 1 ? "day" : "days"}`;
}

function RequestDetails({ request }: { request: LeaveRequest }) {
  return (
    <article className="space-y-5 rounded-xl border p-5">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h3 className="text-lg font-semibold">{request.leaveTypeCode} leave</h3>
        <Status {...request} />
      </div>
      <dl className="grid gap-x-4 gap-y-2 text-sm sm:grid-cols-[10rem_1fr] [&>dt]:text-muted-foreground">
        <dt>Leave dates</dt><dd><Dates {...request} /></dd>
        <dt>Duration</dt><dd>{duration(request.daysTaken)}</dd>
        <dt>Submitted</dt><dd>{timestamp.format(new Date(request.createdAt))}</dd>
        {request.decidedAt && <>
          <dt>Decision time</dt><dd>{timestamp.format(new Date(request.decidedAt))}</dd>
          <dt>Manager ID</dt><dd>{request.decidedById}</dd>
        </>}
        {request.rejectionReason && <>
          <dt>Rejection reason</dt>
          <dd className="whitespace-pre-wrap">{request.rejectionReason}</dd>
        </>}
      </dl>
      <p className="text-xs text-muted-foreground">All times are in Mauritius time (UTC+4).</p>
    </article>
  );
}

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

function SavedRequests({ id, open }: { id: number | null; open: (id: number) => void }) {
  const { expireSession } = useAuth();
  const [data, setData] = useState<LeaveRequest[] | LeaveRequest | null>(null);
  const [error, setError] = useState("");

  useEffect(() => {
    const controller = new AbortController();
    const { signal } = controller;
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
  return Array.isArray(data) ? <RequestList rows={data} open={open} /> : <RequestDetails request={data} />;
}

function focusHeading(node: HTMLHeadingElement | null) {
  node?.focus();
}

export function EmployeeDashboard() {
  const [id, setId] = useState<number | "new" | null>(null);
  const [revision, setRevision] = useState(0);

  return (
    <section className="space-y-5 border-t pt-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h2 key={id} tabIndex={-1} ref={focusHeading}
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
              <Button variant="outline" onClick={() => setId(null)}>
                <ArrowLeft aria-hidden /> My requests
              </Button>
            )}
          </div>
        )}
      </div>
      {id === "new"
        ? <LeaveForm back={() => setId(null)} />
        : <SavedRequests key={`${id}:${revision}`} id={id} open={setId} />}
    </section>
  );
}
