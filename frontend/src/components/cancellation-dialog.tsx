import { useRef, useState } from "react";
import { LoaderCircle, X } from "lucide-react";
import { useAuth } from "@/components/auth-provider";
import { Dates, duration } from "@/components/request-details";
import {
  AlertDialog, AlertDialogAction, AlertDialogCancel, AlertDialogContent,
  AlertDialogDescription, AlertDialogFooter, AlertDialogHeader, AlertDialogTitle, AlertDialogTrigger,
} from "@/components/ui/alert-dialog";
import { Button } from "@/components/ui/button";
import { ApiError } from "@/lib/api";
import { cancelRequest } from "@/lib/employee";
import type { LeaveRequest } from "@/lib/leave";

/**
 * Confirms withdrawal of the displayed Pending revision. Initial focus favours keeping the
 * request. The parent reloads detail when the attempt finishes.
 */
export function CancellationDialog({ request, finish }: {
  request: LeaveRequest;
  finish: (message?: string) => void;
}) {
  const { expireSession, notify, pending } = useAuth();
  const [saving, setSaving] = useState(false);
  const keep = useRef<HTMLButtonElement>(null);
  const popup = useRef<HTMLDivElement>(null);

  /**
   * Prevents repeat confirmation and ignores completion after unmount. A conflict or uncertain
   * result requires a fresh read, never an automatic retry.
   */
  async function confirm() {
    if (saving || pending) return;
    setSaving(true);
    try {
      await cancelRequest(request);
      if (!popup.current) return;
      notify(`Request #${request.id} cancelled.`);
      finish();
    } catch (cause) {
      if (!popup.current) return;
      const status = cause instanceof ApiError ? cause.status : null;
      if (status === 401) return expireSession();
      if (status === 403) return finish("Access denied. Check your account and site address.");
      if (status === 404) return finish("This request is no longer available.");
      if (status === 409) return finish("This request changed. Review the latest details.");
      if (status === 400) return finish("Cancellation was not accepted. Review the request before trying again.");
      finish("Could not confirm cancellation. Check the saved status before trying again.");
    }
  }

  return (
    <AlertDialog onOpenChange={(_, event) => { if (saving) event.cancel(); }}>
      <AlertDialogTrigger disabled={pending} render={
        <Button variant="destructive" className="h-11 px-5 text-destructive" />
      }>
        <X aria-hidden /> Cancel request
      </AlertDialogTrigger>
      <AlertDialogContent ref={popup} initialFocus={keep} className="max-h-[90dvh] overflow-y-auto">
        <AlertDialogHeader>
          <AlertDialogTitle>Cancel request #{request.id}?</AlertDialogTitle>
          <AlertDialogDescription>
            {request.leaveTypeCode} leave · {duration(request.daysTaken)}<br />
            <Dates {...request} /><br />
            This removes the request from manager review. It will stay in My requests as Cancelled.
            You can’t undo this action.
          </AlertDialogDescription>
        </AlertDialogHeader>
        <p role="status" className="text-sm empty:hidden">{saving && "Cancelling request…"}</p>
        <AlertDialogFooter>
          <AlertDialogCancel ref={keep} disabled={saving} className="h-10">Keep request</AlertDialogCancel>
          <AlertDialogAction onClick={confirm} disabled={saving || pending}
            className="h-10 bg-destructive text-danger-foreground hover:bg-danger-hover">
            {saving && <LoaderCircle aria-hidden className="motion-safe:animate-spin" />}
            Confirm cancellation
          </AlertDialogAction>
        </AlertDialogFooter>
      </AlertDialogContent>
    </AlertDialog>
  );
}
