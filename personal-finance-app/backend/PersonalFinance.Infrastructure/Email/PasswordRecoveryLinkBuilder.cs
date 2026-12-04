using Microsoft.Extensions.Options;
using PersonalFinance.Application.Services;

namespace PersonalFinance.Infrastructure.Email;

public sealed class PasswordRecoveryLinkBuilder(IOptions<BrevoOptions> options)
    : IPasswordRecoveryLinkBuilder
{
    public Uri Create(string email, string token)
    {
        var frontendBaseUrl = options.Value.FrontendBaseUrl;
        if (!Uri.TryCreate(frontendBaseUrl, UriKind.Absolute, out var frontendUri)
            || (frontendUri.Scheme != Uri.UriSchemeHttp
                && frontendUri.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException(
                "The password recovery frontend URL is not configured correctly.");
        }

        return new UriBuilder(frontendUri)
        {
            Fragment =
                $"reset-password?email={Uri.EscapeDataString(email)}&token={Uri.EscapeDataString(token)}"
        }.Uri;
    }
}
