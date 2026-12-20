import { useRef, useState } from "react";
import { Check, LoaderCircle, X } from "lucide-react";
import { useAuth } from "@/components/auth-provider";
import { Dates, duration } from "@/components/request-details";
import {
  AlertDialog, AlertDialogAction, AlertDialogCancel, AlertDialogContent,
  AlertDialogDescription, AlertDialogFooter, AlertDialogHeader, AlertDialogTitle, AlertDialogTrigger,
} from "@/components/ui/alert-dialog";
import { Button } from "@/components/ui/button";
import { Textarea } from "@/components/ui/textarea";
import { ApiError } from "@/lib/api";
import type { LeaveRequest } from "@/lib/leave";
import { decide, type Decision, type PendingRequest } from "@/lib/manager";

/**
 * A confirmed decision carries a receipt. A failure may retain a rejection draft bound to the
 * exact request and version.
 */
export type ReviewResult = { saved: LeaveRequest; draft?: never } | {
  message: string;
  draft?: { id: number; version: number; reason: string };
};

/**
 * Confirms one action against the displayed snapshot. Focus starts on the explanation for
 * rejection and on the safe exit for approval. Dismissal is blocked during the write.
 */
export function DecisionDialog({ request, action, initialReason = "", finish }: {
  request: PendingRequest;
  action: Decision["action"];
  initialReason?: string;
  finish: (result?: ReviewResult) => void;
}) {
  const { expireSession, notify, pending } = useAuth();
  const [reason, setReason] = useState(initialReason);
  const [error, setError] = useState("");
  const [saving, setSaving] = useState(false);
  const input = useRef<HTMLTextAreaElement>(null);
  const cancel = useRef<HTMLButtonElement>(null);
  const popup = useRef<HTMLDivElement>(null);
  const rejecting = action === "reject";
  const { id, version } = request;

  /** Keeps the dialog open and returns focus to the field linked to the error. */
  function invalidReason(message: string) {
    setError(message);
    input.current?.focus();
  }

  /**
   * Checks rejection text for immediate feedback and sends the reviewed revision once. Only a
   * confirmed response becomes a receipt. Stale decisions return to the queue for review.
   */
  async function confirm() {
    if (saving || pending) return;
    if (rejecting && (!/\P{White_Space}/u.test(reason) || reason.includes("\0"))) {
      invalidReason(reason.includes("\0") ? "Remove null characters from the reason." : "Enter a rejection reason.");
      return;
    }

    setSaving(true);
    try {
      const saved = await decide(request, rejecting ? { action, reason } : { action });
      if (!popup.current) return;
      notify(`Request #${id} ${saved.status.toLowerCase()}.`);
      finish({ saved });
    } catch (cause) {
      if (!popup.current) return;
      const status = cause instanceof ApiError ? cause.status : null;
      if (status === 401) return expireSession();
      if (status === 403) return finish({ message: "Access denied. Check your account and site address." });
      if (status === 404 || status === 409) {
        return finish({ message: `Request #${id} has changed or is no longer pending. If listed, open it and review the latest details before deciding.` });
      }
      if (status === 400) {
        if (rejecting && cause instanceof ApiError) {
          const problem = await cause.validation?.json().catch(() => null);
          // Model binding and service validation can name the same field with different capitalisation.
          if (problem?.errors?.Reason || problem?.errors?.reason) {
            setSaving(false);
            invalidReason("Check the rejection reason. Enter a non-blank reason without null characters.");
            return;
          }
        }
        return finish({
          message: `Decision not accepted. Review request #${id} again before confirming.`,
          draft: rejecting ? { id, version, reason } : undefined,
        });
      }

      // The write may have committed. Discard the confirmation, never replay it.
      finish({
        message: `Could not confirm the decision for request #${id}. Check the queue and review it again if still pending.`,
        draft: rejecting ? { id, version, reason } : undefined,
      });
    }
  }

  return (
    <AlertDialog onOpenChange={(open, event) => {
      if (saving) event.cancel();
      else if (open) setError("");
    }}>
      <AlertDialogTrigger disabled={pending} render={
        <Button variant={rejecting ? "destructive" : "default"}
          className={rejecting ? "h-11 px-5 text-rose-900" : "h-11 bg-teal-900 px-5 hover:bg-teal-950"} />
      }>
        {rejecting ? <><X aria-hidden /> Reject</> : <><Check aria-hidden /> Approve</>}
      </AlertDialogTrigger>
      <AlertDialogContent ref={popup} initialFocus={rejecting ? input : cancel}
        className="max-h-[90dvh] overflow-y-auto wrap-anywhere">
        <AlertDialogHeader>
          <AlertDialogTitle>{rejecting ? "Reject" : "Approve"} request #{id}?</AlertDialogTitle>
          <AlertDialogDescription>
            {request.employeeDisplayName} (ID {request.employeeId})<br />
            {request.leaveTypeCode} leave · {duration(request.daysTaken)}<br />
            <Dates {...request} />
          </AlertDialogDescription>
        </AlertDialogHeader>
        {rejecting && (
          <div className="space-y-2 text-sm">
            <label htmlFor="reason" className="block font-medium">Rejection reason (required)</label>
            <Textarea id="reason" ref={input} required value={reason} readOnly={saving}
              className="max-h-40 min-h-24 border-neutral-500"
              onChange={event => { setReason(event.target.value); setError(""); }}
              aria-invalid={!!error} aria-describedby={error ? "reason-error reason-help" : "reason-help"} />
            {error && <p id="reason-error" role="alert" className="text-destructive">{error}</p>}
            <p id="reason-help" className="text-muted-foreground">The employee will see this reason.</p>
          </div>
        )}
        <p className="text-sm" role="status">{saving ? "Saving decision…" : "This decision cannot be undone."}</p>
        <AlertDialogFooter>
          <AlertDialogCancel ref={cancel} disabled={saving} className="h-10">Cancel</AlertDialogCancel>
          <AlertDialogAction onClick={confirm} disabled={saving || pending}
            className={rejecting ? "h-10 bg-destructive text-white hover:bg-destructive/90" : "h-10 bg-teal-900 hover:bg-teal-950"}>
            {saving && <LoaderCircle aria-hidden className="motion-safe:animate-spin" />}
            {rejecting ? "Confirm rejection" : "Confirm approval"}
          </AlertDialogAction>
        </AlertDialogFooter>
      </AlertDialogContent>
    </AlertDialog>
  );
}
