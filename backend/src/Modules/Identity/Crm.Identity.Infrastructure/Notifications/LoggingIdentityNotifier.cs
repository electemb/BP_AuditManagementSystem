using Crm.Identity.Application.Abstractions;
using Crm.Identity.Domain.Users;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Crm.Identity.Infrastructure.Notifications;

/// <summary>
/// Stand-in until the notifications module sends real email. In Development it writes the link
/// to the log so that the flow can be completed by hand. Outside Development the link is never
/// logged, because anyone who can read the log could take over the account.
/// </summary>
internal sealed partial class LoggingIdentityNotifier(
    ILogger<LoggingIdentityNotifier> logger, IHostEnvironment environment) : IIdentityNotifier
{
    public Task SendInvitationAsync(User user, Uri setPasswordLink, CancellationToken cancellationToken) =>
        SendAsync("invitation", user, setPasswordLink);

    public Task SendPasswordResetAsync(User user, Uri resetLink, CancellationToken cancellationToken) =>
        SendAsync("password reset", user, resetLink);

    private Task SendAsync(string kind, User user, Uri link)
    {
        if (environment.IsDevelopment())
        {
            LogLink(logger, kind, user.Email, link);
        }
        else
        {
            LogNotSent(logger, kind, user.Id);
        }

        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "DEV ONLY {Kind} link for {Email}: {Link}")]
    private static partial void LogLink(ILogger logger, string kind, string? email, Uri link);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "A {Kind} email for user {UserId} was not sent: no email sender is configured.")]
    private static partial void LogNotSent(ILogger logger, string kind, Guid userId);
}
