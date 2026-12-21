using Leave.Api.Data;
using Leave.Api.Leave;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Leave.Api.Notifications;

/// <summary>Attempts one local notification after the leave transaction has finished, without replaying writes.</summary>
/// <param name="database">The request context, now outside the decision transaction.</param>
/// <param name="settings">The validated local capture policy.</param>
/// <param name="sender">The single-attempt transport.</param>
/// <param name="lifetime">Allows shutdown to interrupt delivery even after a browser disconnects.</param>
/// <param name="logger">Records only operational identifiers and fixed outcome categories.</param>
public sealed class LeaveDecisionNotificationService(AppDbContext database, IOptions<DecisionEmailOptions> settings,
    IEmailSender sender, IHostApplicationLifetime lifetime, ILogger<LeaveDecisionNotificationService> logger)
{
    /// <summary>
    /// Re-reads the committed revision and its account relationships. No browser-supplied address, text or
    /// calendar calculation is used. A failed read, rendering error or ambiguous SMTP result is not retried.
    /// </summary>
    /// <param name="receipt">The committed decision snapshot returned by the request service.</param>
    /// <param name="managerId">The authenticated manager subject that must match the saved decision.</param>
    /// <param name="traceId">The request correlation identifier.</param>
    /// <returns>A task completing after the bounded attempt or a safe failure report.</returns>
    public async Task NotifyAsync(LeaveRequestResponse receipt, long managerId, string traceId)
    {
        try
        {
            var options = settings.Value;
            if (!options.Enabled) return;

            // RequestAborted no longer controls this side effect: the decision has already committed.
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(lifetime.ApplicationStopping);
            deadline.CancelAfter(TimeSpan.FromSeconds(options.OverallTimeoutSeconds));
            var item = await (
                from request in database.LeaveRequests.AsNoTracking()
                join employee in database.Users on request.EmployeeId equals employee.Id
                join manager in database.Users on request.DecidedById equals manager.Id
                where request.Id == receipt.Id && request.Version == receipt.Version
                    && request.DecidedById == managerId && request.DecidedAt != null
                    && employee.Role == UserRole.Employee && manager.Role == UserRole.Manager
                    && (request.Status == LeaveStatus.Approved || request.Status == LeaveStatus.Rejected)
                select new LeaveDecisionNotification(request.Id, employee.Email, employee.DisplayName,
                    manager.DisplayName, request.LeaveTypeCode, request.StartDate, request.EndDate,
                    request.DayPart, request.DaysTaken, request.Status, request.DecidedAt!.Value, request.RejectionReason)
            ).SingleAsync(deadline.Token);
            if (item.Status.ToString() != receipt.Status)
                throw new InvalidOperationException("The decision no longer matches the receipt.");

            var message = LeaveDecisionEmailTemplate.Render(item, options);
            deadline.Token.ThrowIfCancellationRequested();
            await sender.SendAsync(message, deadline.Token);
            logger.LogInformation("Local SMTP accepted decision for request {RequestId} {Status} ({TraceId})",
                receipt.Id, receipt.Status, traceId);
        }
        catch (Exception failure)
        {
            // Even disposal or lookup errors must not turn a committed decision into a misleading HTTP error.
            // SMTP diagnostics can contain addresses or message fragments; never log the exception itself.
            var category = failure switch
            {
                OperationCanceledException when lifetime.ApplicationStopping.IsCancellationRequested => "Shutdown",
                OperationCanceledException or TimeoutException => "Timeout",
                _ => "NotificationError"
            };
            logger.LogWarning("Decision email unconfirmed for request {RequestId} {Status}: {Category} ({TraceId})",
                receipt.Id, receipt.Status, category, traceId);
        }
    }
}
