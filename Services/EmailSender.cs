namespace StudentJournal.Services;

public interface IEmailSender
{
    Task SendAsync(string to, string subject, string htmlBody);
}

/// <summary>
/// Отправка писем для разработки: письмо не отправляется, а выводится в консоль.
/// На этапе развёртывания заменяется на SMTP-реализацию.
/// </summary>
public class ConsoleEmailSender : IEmailSender
{
    private readonly ILogger<ConsoleEmailSender> _logger;
    public ConsoleEmailSender(ILogger<ConsoleEmailSender> logger) => _logger = logger;

    public Task SendAsync(string to, string subject, string htmlBody)
    {
        _logger.LogWarning("ПИСЬМО (dev) → {To}\nТема: {Subject}\n{Body}", to, subject, htmlBody);
        return Task.CompletedTask;
    }
}
