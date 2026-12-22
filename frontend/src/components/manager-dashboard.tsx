"use client";

import { useEffect, useRef, useState } from "react";
import { ArrowLeft, RefreshCw } from "lucide-react";
import { useAuth } from "@/components/auth-provider";
import { DecisionDialog, type ReviewResult } from "@/components/decision-dialog";
import { EmptyList, focusHeading, RequestList } from "@/components/request-list";
import { RequestDetails } from "@/components/request-details";
import { Button } from "@/components/ui/button";
import { ApiError } from "@/lib/api";
import { getPending, listHistory, listPending, type HistoricalRequest, type PendingRequest } from "@/lib/manager";

/** Keep the selected outcome outside the replaceable network snapshot. */
type Outcome = "All" | HistoricalRequest["status"];
type HistoryFilter = { filter: Outcome; setFilter: (value: Outcome) => void };

/** Historical details are a read-only part of the snapshot, never an actionable review. */
function HistoryView({ rows, filter, setFilter }: HistoryFilter & { rows: HistoricalRequest[] }) {
  const returning = useRef(false);
  const [selected, setSelected] = useState<HistoricalRequest>();
  if (!rows.length) return <EmptyList>No decisions yet</EmptyList>;
  if (selected) return (
    <>
      <h3 tabIndex={-1} ref={focusHeading} className="text-lg font-semibold">Decision for request #{selected.id}</h3>
      <RequestDetails request={selected} />
      <Button variant="outline" onClick={() => { returning.current = true; setSelected(undefined); }}>
        <ArrowLeft aria-hidden /> Back to history
      </Button>
    </>
  );

  const visible = rows.filter(row => filter === "All" || row.status === filter);
  return (
    <>
      <div className="flex flex-wrap items-center justify-between gap-3 text-sm">
        <label className="flex items-center gap-3 font-medium">
          Outcome
          <select ref={node => {
            if (node && returning.current) {
              returning.current = false;
              node.focus();
            }
          }} className="control" data-filtered={filter !== "All"} value={filter} onChange={event => {
            const value = event.target.value;
            if (value === "All" || value === "Approved" || value === "Rejected") setFilter(value);
          }}>
            <option>All</option><option>Approved</option><option>Rejected</option>
          </select>
        </label>
        <p role="status" className="text-muted-foreground">{visible.length} {visible.length === 1 ? "decision" : "decisions"} · Newest first</p>
      </div>
      {visible.length ? <RequestList rows={visible} open={id => setSelected(rows.find(row => row.id === id))} /> :
        <EmptyList>No {filter.toLowerCase()} requests</EmptyList>}
    </>
  );
}

/**
 * Loads shared history, the queue or one reviewable snapshot. Only a successful
 * detail read mounts the decision controls.
 */
function ManagerView({ history, id, open, finish, draft, filter, setFilter }: HistoryFilter & {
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
  if (!data) return <p role="status">{history ? "Loading decision history…" : id === null ? "Loading pending requests…" : "Loading request…"}</p>;
  if ("decisions" in data) return <HistoryView filter={filter} setFilter={setFilter} rows={data.decisions} />;
  if (Array.isArray(data)) return data.length ? <>
    <p role="status" className="text-sm text-muted-foreground">{data.length} {data.length === 1 ? "request" : "requests"} · Oldest first</p>
    <RequestList rows={data} open={open} />
  </> : <EmptyList>No pending requests</EmptyList>;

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


/**
 * Switches between history, the shared queue and individual review. Changing the key on refresh discards
 * stale data and confirmation state.
 */
export function ManagerDashboard() {
  const [view, setView] = useState<"pending" | "history" | number>("pending");
  const [filter, setFilter] = useState<Outcome>("All");
  const history = view === "history";
  const id = typeof view === "number" ? view : null;
  const [revision, setRevision] = useState(0);
  const [result, setResult] = useState<ReviewResult>();

  /**
   * Returns to a freshly loaded queue after a confirmed decision or with recovery guidance on failure.
   */
  function finish(outcome?: ReviewResult) {
    setResult(outcome);
    setView("pending");
  }

  return (
    <section className="space-y-5 border-t pt-6">
      <div role="group" aria-label="Manager views" className="flex flex-wrap gap-x-5 border-b">
        {(["pending", "history"] as const).map(target => (
          <button type="button" key={target} aria-pressed={target === (history ? "history" : "pending")}
            className="min-h-11 border-b-2 border-transparent rounded-t-lg px-3 text-sm font-semibold text-muted-foreground hover:bg-muted hover:text-primary aria-pressed:bg-accent aria-pressed:border-primary aria-pressed:text-primary"
            onClick={() => {
              if (target === view) return;
              setResult(undefined);
              setView(target);
            }}>
            {target === "history" ? "Decision history" : "Pending requests"}
          </button>
        ))}
      </div>
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h2 key={history ? "history" : id} tabIndex={-1} ref={focusHeading}
          className="view-title">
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
      {id === null && result && <p role="alert" className="panel text-sm text-destructive">{result.message}</p>}
      <ManagerView history={history} key={`${history}:${id}:${revision}`} id={id}
        filter={filter} setFilter={setFilter} open={setView} finish={finish} draft={result?.draft} />
    </section>
  );
}
