import { displayDate } from "@/lib/calendar-date";
import { periodLabels, type LeaveDetails, type LeaveRequest } from "@/lib/leave";
import type { HistoricalRequest, PendingRequest } from "@/lib/manager";

/** Pairs each state with a colour while retaining a visible text label. */
const statusStyles = {
  Pending: "bg-pending text-pending-foreground",
  Approved: "bg-approved text-approved-foreground",
  Rejected: "bg-rejected text-rejected-foreground",
  Cancelled: "bg-cancelled text-cancelled-foreground",
};

/** Display UTC audit instants in Mauritius time regardless of the device time zone. */
const timestamp = new Intl.DateTimeFormat("en-GB", {
  timeZone: "Indian/Mauritius", dateStyle: "medium", timeStyle: "short",
});

/**
 * Formats date-only values in Mauritius to avoid shifting them across midnight. A single date is shown
 * once, alongside the saved period.
 */
export function Dates({ startDate, endDate, dayPart }: LeaveDetails) {
  return (
    <span className="text-sm font-medium tabular-nums text-detail">
      <time dateTime={startDate}>{displayDate(startDate)}</time>
      {startDate !== endDate && <> to <time dateTime={endDate}>{displayDate(endDate)}</time></>}
      <span className="block font-normal text-muted-foreground">{periodLabels[dayPart]}</span>
    </span>
  );
}

/** Names the saved state so colour is not the only cue. */
export function Status({ status }: LeaveDetails) {
  return (
    <span className={`inline-flex items-center rounded-full px-3 py-1 text-[0.8125rem] font-semibold ${statusStyles[status]}`}>
      {status}
    </span>
  );
}

/** Formats a working-day quantity for either a charge or a balance. */
export function duration(days: number) {
  return `${days} working ${days === 1 || days === 0.5 ? "day" : "days"}`;
}

/**
 * Renders only the fields available in the supplied projection: employee identity for review,
 * decision details for saved outcomes. The duration comes from the server.
 */
export function RequestDetails({ request }: { request: LeaveRequest | PendingRequest | HistoricalRequest }) {
  return (
    <article className="panel space-y-5">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h3 className="text-lg font-semibold">{request.leaveTypeCode} leave</h3>
        <Status {...request} />
      </div>
      <dl className="grid gap-x-4 gap-y-3 border-y py-5 text-[0.9375rem] sm:grid-cols-[10rem_1fr] [&>dt]:text-muted-foreground">
        {"employeeId" in request && <>
          <dt>Employee</dt><dd className="font-medium">{request.employeeDisplayName} (ID {request.employeeId})</dd>
        </>}
        <dt>Leave dates</dt><dd><Dates {...request} /></dd>
        <dt>Duration</dt><dd className="font-semibold tabular-nums">{duration(request.daysTaken)}</dd>
        <dt>Submitted</dt><dd className="tabular-nums text-detail">{timestamp.format(new Date(request.createdAt))}</dd>
        {"decidedAt" in request && request.decidedAt && <>
          <dt>Decision time</dt><dd className="tabular-nums text-detail">{timestamp.format(new Date(request.decidedAt))}</dd>
          {"managerDisplayName" in request ? <>
            <dt>Decided by</dt><dd>{request.managerDisplayName} (ID {request.decidedById})</dd>
          </> : <><dt>Manager ID</dt><dd>{request.decidedById}</dd></>}
        </>}
        {"rejectionReason" in request && request.rejectionReason && <>
          <dt>Rejection reason</dt>
          <dd className="whitespace-pre-wrap">{request.rejectionReason}</dd>
        </>}
      </dl>
      <p className="text-sm text-muted-foreground">All times are in Mauritius time (UTC+4).</p>
    </article>
  );
}
