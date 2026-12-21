import { periodLabels, type LeaveDetails, type LeaveRequest } from "@/lib/leave";
import type { HistoricalRequest, PendingRequest } from "@/lib/manager";

/** Pairs each state with a colour while retaining a visible text label. */
const statusStyles = {
  Pending: "bg-amber-100 text-amber-950",
  Approved: "bg-emerald-100 text-emerald-900",
  Rejected: "bg-rose-100 text-rose-900",
  Cancelled: "bg-slate-100 text-slate-800",
};

/** Display UTC audit instants in Mauritius time regardless of the device time zone. */
const timestamp = new Intl.DateTimeFormat("en-GB", {
  timeZone: "Indian/Mauritius", dateStyle: "medium", timeStyle: "short",
});

/**
 * Shows calendar dates verbatim to avoid shifting them across midnight. A single date is shown
 * once, alongside the saved period.
 */
export function Dates({ startDate, endDate, dayPart }: LeaveDetails) {
  return (
    <span className="text-sm tabular-nums">
      <time>{startDate}</time>
      {startDate !== endDate && <> to <time>{endDate}</time></>}
      <span className="block font-medium">{periodLabels[dayPart]}</span>
    </span>
  );
}

/** Names the saved state so colour is not the only cue. */
export function Status({ status }: LeaveDetails) {
  return (
    <span className={`rounded-full px-3 py-1 text-xs font-semibold ${statusStyles[status]}`}>
      {status}
    </span>
  );
}

/** Formats a working-day quantity for either a charge or a balance. */
export function duration(days: number) {
  return `${days} working ${days === 1 ? "day" : "days"}`;
}

/**
 * Renders only the fields available in the supplied projection: employee identity for review,
 * decision details for saved outcomes. The duration comes from the server.
 */
export function RequestDetails({ request }: { request: LeaveRequest | PendingRequest | HistoricalRequest }) {
  return (
    <article className="space-y-5 rounded-xl border p-5">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h3 className="text-lg font-semibold">{request.leaveTypeCode} leave</h3>
        <Status {...request} />
      </div>
      <dl className="grid gap-x-4 gap-y-2 text-sm sm:grid-cols-[10rem_1fr] [&>dt]:text-muted-foreground">
        {"employeeId" in request && <>
          <dt>Employee</dt><dd className="font-medium">{request.employeeDisplayName} (ID {request.employeeId})</dd>
        </>}
        <dt>Leave dates</dt><dd><Dates {...request} /></dd>
        <dt>Duration</dt><dd>{duration(request.daysTaken)}</dd>
        <dt>Submitted</dt><dd>{timestamp.format(new Date(request.createdAt))}</dd>
        {"decidedAt" in request && request.decidedAt && <>
          <dt>Decision time</dt><dd>{timestamp.format(new Date(request.decidedAt))}</dd>
          {"managerDisplayName" in request ? <>
            <dt>Decided by</dt><dd>{request.managerDisplayName} (ID {request.decidedById})</dd>
          </> : <><dt>Manager ID</dt><dd>{request.decidedById}</dd></>}
        </>}
        {"rejectionReason" in request && request.rejectionReason && <>
          <dt>Rejection reason</dt>
          <dd className="whitespace-pre-wrap">{request.rejectionReason}</dd>
        </>}
      </dl>
      <p className="text-xs text-muted-foreground">All times are in Mauritius time (UTC+4).</p>
    </article>
  );
}
