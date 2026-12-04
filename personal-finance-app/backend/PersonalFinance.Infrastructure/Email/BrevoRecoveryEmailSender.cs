using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PersonalFinance.Application.Services;

namespace PersonalFinance.Infrastructure.Email;

public sealed class BrevoRecoveryEmailSender(
    IOptions<BrevoOptions> options,
    ISmtpEmailClientFactory smtpClientFactory,
    ILogger<BrevoRecoveryEmailSender> logger) : IRecoveryEmailSender
{
    public async Task SendPasswordResetAsync(
        string recipientEmail,
        Uri resetLink,
        CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        ValidateSettings(settings);

        if (string.IsNullOrWhiteSpace(recipientEmail))
            throw new RecoveryEmailDeliveryException("The password recovery email recipient is invalid.");

        if (!resetLink.IsAbsoluteUri)
            throw new RecoveryEmailDeliveryException("The password recovery link is invalid.");

        using var message = new MailMessage
        {
            From = new MailAddress(settings.SenderEmail!, settings.SenderName),
            Subject = "Password recovery",
            Body = CreateHtmlContent(resetLink),
            IsBodyHtml = true
        };
        message.To.Add(recipientEmail);

        try
        {
            using var smtpClient = smtpClientFactory.Create(settings);
            await smtpClient.SendAsync(message, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (RecoveryEmailDeliveryException)
        {
            throw;
        }
        catch (SmtpException exception)
        {
            // Do not log the recipient, reset link, SMTP password, or SMTP username.
            logger.LogWarning(exception, "Brevo SMTP could not deliver a password recovery email.");
            throw new RecoveryEmailDeliveryException("The password recovery email could not be sent.", exception);
        }
    }

    private static void ValidateSettings(BrevoOptions settings)
    {
        if (string.IsNullOrWhiteSpace(settings.SmtpHost) ||
            settings.SmtpPort is < 1 or > 65535 ||
            string.IsNullOrWhiteSpace(settings.SmtpUsername) ||
            string.IsNullOrWhiteSpace(settings.SmtpPassword) ||
            string.IsNullOrWhiteSpace(settings.SenderEmail))
        {
            throw new RecoveryEmailDeliveryException(
                "The password recovery email configuration is incomplete.");
        }
    }

    private static string CreateHtmlContent(Uri resetLink)
    {
        var encodedLink = WebUtility.HtmlEncode(resetLink.AbsoluteUri);
        return $"<p>We received a request to reset your password.</p>" +
               $"<p><a href=\"{encodedLink}\">Reset password</a></p>" +
               "<p>If you did not make this request, you can ignore this email.</p>";
    }
}
