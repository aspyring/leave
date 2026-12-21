"use client";

import { useEffect, useRef, useState } from "react";
import { ArrowLeft, CalendarCheck, ChevronRight, RefreshCw } from "lucide-react";
import { useAuth } from "@/components/auth-provider";
import { DecisionDialog, type ReviewResult } from "@/components/decision-dialog";
import { Dates, duration, RequestDetails, Status } from "@/components/request-details";
import { Button } from "@/components/ui/button";
import { ApiError } from "@/lib/api";
import { getPending, listHistory, listPending, type HistoricalRequest, type PendingRequest } from "@/lib/manager";

/**
 * Displays a successfully loaded queue, including an empty state. Opening a row passes its key
 * rather than treating the list as a current review.
 */
function RequestList({ rows, open }: { rows: (PendingRequest | HistoricalRequest)[]; open: (id: number) => void }) {
  if (!rows.length) return (
    <div className="rounded-xl border border-dashed bg-teal-50/40 px-4 py-12 text-center">
      <CalendarCheck aria-hidden className="mx-auto mb-3 size-8 text-teal-800" />
      <p className="font-medium">No pending requests</p>
      <p className="mt-1 text-sm text-muted-foreground">Refresh to check for new leave requests.</p>
    </div>
  );

  return (
    <ul className="divide-y rounded-xl border">
      {rows.map(row => (
        <li key={row.id}>
          <button type="button" onClick={() => open(row.id)}
            className="grid w-full grid-cols-[1fr_auto] items-center gap-x-3 gap-y-2 rounded-xl p-4 text-left hover:bg-teal-50 md:grid-cols-[1fr_14rem_8rem_auto_auto]">
            <span className="grid gap-1">
              <span className="font-medium">{row.employeeDisplayName}</span>
              <span className="text-sm text-muted-foreground">Employee ID {row.employeeId}</span>
            </span>
            <span className="col-span-full grid gap-1 md:col-span-1">
              <span className="font-medium">{row.leaveTypeCode} leave <span className="text-sm font-normal text-muted-foreground">#{row.id}</span></span>
              <Dates {...row} />
            </span>
            <span className="text-sm text-muted-foreground">{duration(row.daysTaken)}</span>
            <span className="col-start-2 row-start-1 justify-self-end md:col-auto md:row-auto"><Status {...row} /></span>
            <span className="flex items-center justify-self-end text-sm font-medium text-teal-900">
              <span className="md:sr-only">{row.status === "Pending" ? "Review" : "View details"}</span><ChevronRight aria-hidden className="size-4" />
            </span>
          </button>
        </li>
      ))}
    </ul>
  );
}

/** Preserves the outcome filter while inspecting a decision, without mounting review controls. */
function HistoryView({ rows }: { rows: HistoricalRequest[] }) {
  const [filter, setFilter] = useState<"All" | HistoricalRequest["status"]>("All");
  const returning = useRef(false);
  const [selected, setSelected] = useState<HistoricalRequest>();
  if (!rows.length) return <p role="status">No decisions yet.</p>;
  if (selected) return (
    <>
      <h3 tabIndex={-1} ref={focusHeading} className="font-semibold">Decision for request #{selected.id}</h3>
      <RequestDetails request={selected} />
      <Button variant="outline" onClick={() => { returning.current = true; setSelected(undefined); }}>
        <ArrowLeft aria-hidden /> Back to history
      </Button>
    </>
  );

  const visible = rows.filter(row => filter === "All" || row.status === filter);
  return (
    <>
      <label className="flex items-center gap-3 text-sm font-medium">
        Outcome
        <select ref={node => {
          if (node && returning.current) {
            returning.current = false;
            node.focus();
          }
        }} className="rounded-md border px-3 py-2" value={filter} onChange={event => {
          const value = event.target.value;
          if (value === "All" || value === "Approved" || value === "Rejected") setFilter(value);
        }}>
          <option>All</option><option>Approved</option><option>Rejected</option>
        </select>
      </label>
      {visible.length ? <RequestList rows={visible} open={id => setSelected(rows.find(row => row.id === id))} /> :
        <p role="status">No {filter.toLowerCase()} requests.</p>}
    </>
  );
}

/**
 * Loads shared history, the queue or one reviewable snapshot. Only a successful
 * detail read mounts the decision controls.
 */
function ManagerView({ history, id, open, finish, draft }: {
  history: boolean;
  id: number | null;
  open: (id: number) => void;
  finish: (result?: ReviewResult) => void;
  draft?: ReviewResult["draft"];
}) {
  const { expireSession } = useAuth();
  const [data, setData] = useState<{ decisions: HistoricalRequest[] } | PendingRequest[] | PendingRequest | null>(null);
  const [error, setError] = useState("");

  useEffect(() => {
    const controller = new AbortController();
    const { signal } = controller;
    /** Ignores obsolete reads and distinguishes a vanished queue item from a service failure. */
    async function load() {
      try {
        const result = history ? { decisions: await listHistory(signal) } :
          id === null ? await listPending(signal) : await getPending(id, signal);
        if (!signal.aborted) setData(result);
      } catch (cause) {
        if (signal.aborted) return;
        const status = cause instanceof ApiError ? cause.status : null;
        if (status === 401) return expireSession();
        if (status === 404 && id !== null) setError("This request is no longer available. Return to pending requests.");
        else if (status === 403) setError("Access denied. Check your account and site address.");
        else if (history) setError("Could not load decision history. Check your connection and refresh.");
        else setError("Could not load pending requests. Check your connection and refresh.");
      }
    }
    void load();
    return () => controller.abort();
  }, [expireSession, history, id]);

  if (error) return <p role="alert" className="text-sm text-destructive">{error}</p>;
  if (!data) return <p role="status">{history ? "Loading decision history..." : id === null ? "Loading pending requests…" : "Loading request…"}</p>;
  if ("decisions" in data) return <HistoryView rows={data.decisions} />;
  if (Array.isArray(data)) return <RequestList rows={data} open={open} />;

  // Only restore a failed rejection on the same freshly loaded request version.
  const reason = draft?.id === data.id && draft.version === data.version ? draft.reason : "";
  return (
    <>
      <RequestDetails request={data} />
      <div className="flex flex-wrap justify-end gap-3">
        <DecisionDialog request={data} action="reject" initialReason={reason} finish={finish} />
        <DecisionDialog request={data} action="approve" finish={finish} />
      </div>
    </>
  );
}

/** Announces view changes by moving keyboard focus to the newly mounted heading. */
function focusHeading(node: HTMLHeadingElement | null) {
  node?.focus();
}

/**
 * Switches between history, the shared queue and individual review. Changing the key on refresh discards
 * stale data and confirmation state.
 */
export function ManagerDashboard() {
  const [history, setHistory] = useState(false);
  const [id, setId] = useState<number | null>(null);
  const [revision, setRevision] = useState(0);
  const [result, setResult] = useState<ReviewResult>();

  /**
   * Returns to a freshly loaded queue with a receipt or recovery message, or neither for ordinary
   * navigation.
   */
  function finish(outcome?: ReviewResult) {
    setResult(outcome);
    setId(null);
  }

  return (
    <section className="space-y-5 border-t pt-6">
      <div role="group" aria-label="Manager views" className="flex flex-wrap gap-2">
        <Button variant={history ? "outline" : "default"} aria-pressed={!history}
          onClick={() => { if (history) { setHistory(false); finish(); } }}>Pending requests</Button>
        <Button variant={history ? "default" : "outline"} aria-pressed={history}
          onClick={() => { if (!history) { setHistory(true); finish(); } }}>Decision history</Button>
      </div>
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h2 key={history ? "history" : id} tabIndex={-1} ref={focusHeading}
          className="text-2xl font-semibold tracking-tight outline-none">
          {history ? "Decision history" : id === null ? "Pending requests" : `Review request #${id}`}
        </h2>
        <div className="flex flex-wrap items-center gap-2">
          <Button variant="ghost" onClick={() => setRevision(value => value + 1)}>
            <RefreshCw aria-hidden /> Refresh
          </Button>
          {id !== null && (
            <Button variant="outline" onClick={() => finish()}>
              <ArrowLeft aria-hidden /> Pending requests
            </Button>
          )}
        </div>
      </div>
      {id === null && result && ("saved" in result ? (
        <div role="status" className="space-y-2">
          <p className="font-medium">Decision saved for request #{result.saved.id}</p>
          <RequestDetails request={result.saved} />
        </div>
      ) : <p role="alert" className="text-sm text-destructive">{result.message}</p>)}
      <ManagerView history={history} key={`${history}:${id}:${revision}`} id={id} open={nextId => {
        if (result && "saved" in result) setResult(undefined);
        setId(nextId);
      }} finish={finish} draft={result?.draft} />
    </section>
  );
}
