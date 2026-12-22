import { CalendarDays, ChevronRight } from "lucide-react";
import { Dates, duration, Status } from "@/components/request-details";
import type { LeaveRequest } from "@/lib/leave";
import type { HistoricalRequest, PendingRequest } from "@/lib/manager";

/** Focus the new view without inserting an extra stop into normal keyboard navigation. */
export function focusHeading(node: HTMLHeadingElement | null) {
  node?.focus();
}

/** Announce a genuine empty response separately from an empty filtered result. */
export function EmptyList({ children }: { children: React.ReactNode }) {
  return (
    <div role="status" className="panel border-dashed text-center font-medium">
      <CalendarDays aria-hidden className="mx-auto mb-3 size-7 text-primary" />
      {children}
    </div>
  );
}

/** Each row is one keyboard stop. Only manager projections carry employee identity. */
export function RequestList({ rows, open }: {
  rows: (LeaveRequest | HistoricalRequest | PendingRequest)[];
  open: (id: number) => void;
}) {
  return (
    <ul className="divide-y rounded-xl border bg-card">
      {rows.map(row => (
        <li key={row.id}>
          <button type="button" onClick={() => open(row.id)}
            className="grid w-full grid-cols-[minmax(0,1fr)_auto_auto] items-center gap-x-3 gap-y-2 rounded-lg p-4 text-left hover:bg-accent focus-visible:bg-accent md:grid-cols-[minmax(0,1fr)_minmax(14rem,1.25fr)_8rem_6rem_1rem]">
            <span className="grid gap-1 font-semibold">
              {"employeeId" in row ? <>
                {row.employeeDisplayName}
                <span className="text-sm font-normal text-muted-foreground">Employee ID {row.employeeId}</span>
              </> : <>
                {row.leaveTypeCode} leave
                <span className="text-sm font-normal text-muted-foreground">Request #{row.id}</span>
              </>}
            </span>
            <span className="col-span-full grid gap-1 md:col-span-1 lg:[&_span.block]:inline lg:[&_span.block]:before:content-['_·_']">
              {"employeeId" in row && <span className="font-medium">{row.leaveTypeCode} leave
                <span className="text-sm text-muted-foreground"> #{row.id}</span>
              </span>}
              <Dates {...row} />
            </span>
            <span className="col-span-full text-sm font-semibold tabular-nums md:col-span-1">{duration(row.daysTaken)}</span>
            <span className="col-start-2 row-start-1 md:col-auto md:row-auto"><Status {...row} /></span>
            <span className="col-start-3 row-start-1 text-primary md:col-auto md:row-auto">
              <span className="sr-only">{"employeeId" in row && row.status === "Pending" ? "Review" : "View details"}</span>
              <ChevronRight aria-hidden className="size-4" />
            </span>
          </button>
        </li>
      ))}
    </ul>
  );
}
