using System.Net.Http.Json;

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

/// <summary>
/// Отправка писем через HTTP API Brevo (https://api.brevo.com).
/// Нужна, потому что бесплатный Render блокирует исходящий SMTP (порты 25, 465, 587), а HTTPS открыт.
/// Включается, если заданы Email__Brevo__ApiKey и Email__From (адрес должен быть подтверждён в Brevo).
/// </summary>
public class BrevoEmailSender : IEmailSender
{
    private readonly HttpClient _http;
    private readonly IConfiguration _config;
    private readonly ILogger<BrevoEmailSender> _logger;

    public BrevoEmailSender(HttpClient http, IConfiguration config, ILogger<BrevoEmailSender> logger)
    {
        _http = http;
        _config = config;
        _logger = logger;
    }

    public async Task SendAsync(string to, string subject, string htmlBody)
    {
        var apiKey = _config["Email:Brevo:ApiKey"]!;
        var from = _config["Email:From"]!;
        var fromName = _config["Email:FromName"] ?? "Журнал успеваемости";

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.brevo.com/v3/smtp/email");
        request.Headers.Add("api-key", apiKey);
        request.Content = JsonContent.Create(new
        {
            sender = new { name = fromName, email = from },
            to = new[] { new { email = to } },
            subject,
            htmlContent = htmlBody
        });

        try
        {
            using var response = await _http.SendAsync(request);
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync();
                _logger.LogError("Brevo: письмо для {To} не отправлено, {Status}: {Body}", to, (int)response.StatusCode, body);
            }
        }
        catch (Exception ex)
        {
            // Письмо не должно ронять страницу: пользователь всё равно увидит «Письмо отправлено»
            _logger.LogError(ex, "Brevo: ошибка при отправке письма для {To}", to);
        }
    }
}
