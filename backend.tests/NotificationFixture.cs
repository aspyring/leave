using System.Collections.Concurrent;
using Leave.Api.Notifications;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Leave.Api.Tests;

/// <summary>Records application attempts rather than pretending to verify SMTP acceptance.</summary>
public class NotificationFixture : ApiFixture, IEmailSender
{
    /// <summary>Captures the exact messages passed to the sender, including failed attempts.</summary>
    internal ConcurrentQueue<MimeMessage> Attempts { get; } = new();

    /// <summary>Separates cases sharing a class fixture without clearing another request's observations.</summary>
    /// <param name="id">The generated request key.</param>
    /// <returns>All attempts for this reference, including duplicate submissions.</returns>
    internal IEnumerable<MimeMessage> ForRequest(long id) =>
        Attempts.Where(message => message.Subject?.StartsWith($"Leave request #{id} ", StringComparison.Ordinal) == true);

    /// <summary>Allows a test to pause or fail the sender after it has observed the message.</summary>
    internal Func<CancellationToken, Task> Deliver { get; set; } = _ => Task.CompletedTask;

    /// <summary>Allows a test to exercise the disabled path before the host starts.</summary>
    internal DecisionEmailOptions Policy { get; set; } = DecisionEmailOptionsTests.Local;

    /// <inheritdoc />
    protected override void ConfigureTestServices(IServiceCollection services)
    {
        services.AddSingleton(Options.Create(Policy));
        services.AddSingleton<IEmailSender>(this);
    }

    /// <inheritdoc />
    public Task SendAsync(MimeMessage message, CancellationToken token)
    {
        Attempts.Enqueue(message);
        return Deliver(token);
    }
}
