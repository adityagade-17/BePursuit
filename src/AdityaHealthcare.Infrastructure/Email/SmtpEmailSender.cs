using System.Net;
using System.Net.Mail;
using AdityaHealthcare.Application.Common;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AdityaHealthcare.Infrastructure.Email;

public class EmailOptions
{
    /// <summary>SMTP server. When empty, emails are written to PickupFolder instead of being sent.</summary>
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public bool UseTls { get; set; } = true;
    public string UserName { get; set; } = "";
    public string Password { get; set; } = "";
    public string From { get; set; } = "no-reply@localhost";
    public string PickupFolder { get; set; } = "App_Data/mail";
}

public class SmtpEmailSender(IOptions<EmailOptions> options, IOptions<SiteOptions> site, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(string to, string subject, string body, CancellationToken ct)
    {
        try
        {
            var settings = options.Value;
            using var message = new MailMessage(new MailAddress(settings.From, site.Value.Name), new MailAddress(to))
            {
                Subject = subject,
                Body = body
            };
            using var client = new SmtpClient();
            if (settings.Host.Length > 0)
            {
                client.Host = settings.Host;
                client.Port = settings.Port;
                client.EnableSsl = settings.UseTls;
                if (settings.UserName.Length > 0) client.Credentials = new NetworkCredential(settings.UserName, settings.Password);
            }
            else
            {
                client.DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory;
                client.PickupDirectoryLocation = Directory.CreateDirectory(settings.PickupFolder).FullName;
            }
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            await client.SendMailAsync(message, timeout.Token);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not send the email \"{Subject}\".", subject);
        }
    }
}
