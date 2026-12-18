import type { LeaveDetails, LeaveRequest } from "@/lib/leave";
import type { PendingRequest } from "@/lib/manager";

const statusStyles = {
  Pending: "bg-amber-100 text-amber-950",
  Approved: "bg-emerald-100 text-emerald-900",
  Rejected: "bg-rose-100 text-rose-900",
  Cancelled: "bg-slate-100 text-slate-800",
};

const timestamp = new Intl.DateTimeFormat("en-GB", {
  timeZone: "Indian/Mauritius", dateStyle: "medium", timeStyle: "short",
});

export function Dates({ startDate, endDate }: LeaveDetails) {
  return (
    <span className="text-sm tabular-nums">
      <time>{startDate}</time>
      {startDate !== endDate && <> to <time>{endDate}</time></>}
    </span>
  );
}

export function Status({ status }: LeaveDetails) {
  return (
    <span className={`rounded-full px-3 py-1 text-xs font-semibold ${statusStyles[status]}`}>
      {status}
    </span>
  );
}

export function duration(days: number) {
  return `${days} working ${days === 1 ? "day" : "days"}`;
}

export function RequestDetails({ request }: { request: LeaveRequest | PendingRequest }) {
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
          <dt>Manager ID</dt><dd>{request.decidedById}</dd>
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
