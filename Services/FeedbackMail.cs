using System.Net;
using System.Net.Mail;
using System.Text;

namespace SmartParking.Services;

public sealed class FeedbackMail(IConfiguration config, IFeedbackTransport transport)
{
    public const string Subject = "Góp ý về SmartParking";
    public const int MaxLength = 1000;
    public string? Recipient { get; } = Address(config["Feedback:Recipient"]);
    private readonly string? sender = Address(config["Feedback:Sender"]);
    private readonly string? password = config["Feedback:AppPassword"];
    public bool CanSend => Recipient != null && sender != null && !string.IsNullOrWhiteSpace(password);

    public static string? Address(string? text) =>
        MailAddress.TryCreate(text?.Trim(), out var address) && address.Address == text?.Trim()
            ? address.Address : null;

    public async Task SendAsync(string body, string? replyTo, CancellationToken cancellation)
    {
        if (!CanSend) throw new InvalidOperationException();
        using var message = new MailMessage(sender!, Recipient!, Subject, body)
        {
            SubjectEncoding = Encoding.UTF8, BodyEncoding = Encoding.UTF8
        };
        if (replyTo != null) message.ReplyToList.Add(new MailAddress(replyTo));
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        await transport.SendAsync(message, timeout.Token);
    }
}

public interface IFeedbackTransport
{
    Task SendAsync(MailMessage message, CancellationToken cancellation);
}

public sealed class GmailTransport(IConfiguration config) : IFeedbackTransport
{
    public async Task SendAsync(MailMessage message, CancellationToken cancellation)
    {
        using var client = new SmtpClient("smtp.gmail.com", 587)
        {
            EnableSsl = true, Credentials = new NetworkCredential(message.From!.Address, config["Feedback:AppPassword"])
        };
        await client.SendMailAsync(message, cancellation);
    }
}
