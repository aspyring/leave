import { useEffect, useState } from "react";
import { useAuth } from "@/components/auth-provider";
import { ApiError } from "@/lib/api";
import { getHolidays, listRequests } from "@/lib/employee";
import type { HolidayCalendar } from "@/lib/working-days";
import type { Occupancy } from "@/lib/leave-availability";

/**
 * Keeps a failed or pending calendar distinct from an empty set of exclusions. The request key
 * hides stale results synchronously; aborting the old read prevents a late response taking over.
 */
export function useHolidays(year: number) {
  const { user, expireSession } = useAuth();
  const [retry, setRetry] = useState(0);
  const [snapshot, setSnapshot] = useState<{ key: string; rows: HolidayCalendar | null }>();
  const key = `${user?.id}:${year}:${retry}`;
  useEffect(() => {
    const controller = new AbortController();
    const { signal } = controller;
    getHolidays(year, signal).then(rows => {
      if (!signal.aborted) setSnapshot({ key, rows });
    }).catch(error => {
      if (signal.aborted) return;
      if (error instanceof ApiError && error.status === 401) return expireSession();
      setSnapshot({ key, rows: null });
    });
    return () => controller.abort();
  }, [year, key, expireSession]);

  const rows = snapshot?.key === key ? snapshot.rows : undefined;
  return { rows: rows ?? undefined, failed: rows === null, retry: () => setRetry(n => n + 1) };
}


/** A missing read is unknown, not evidence that a period is free. */
export function useBookings(revision: number) {
  const { user, expireSession } = useAuth();
  // Key owner data by both identity and refresh attempt so old responses cannot mark a new form.
  const [availability, setAvailability] = useState<{ key: string; rows: Occupancy[] | null }>();
  const key = user?.id + ":" + revision;
  const requests = availability?.key === key ? availability.rows : undefined;
  useEffect(() => {
    const controller = new AbortController();
    const { signal } = controller;
    listRequests(signal).then(rows => {
      if (!signal.aborted) setAvailability({ key, rows });
    }).catch(error => {
      if (signal.aborted) return;
      if (error instanceof ApiError && error.status === 401) return expireSession();
      setAvailability({ key, rows: null });
    });
    return () => controller.abort();
  }, [key, expireSession]);

  return requests;
}
