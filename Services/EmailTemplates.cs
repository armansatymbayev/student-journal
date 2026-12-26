using System.Text.Encodings.Web;

namespace StudentJournal.Services;

/// <summary>
/// HTML-шаблоны писем. Вёрстка на таблицах и встроенных стилях:
/// почтовые клиенты плохо понимают внешний CSS и flex.
/// </summary>
public static class EmailTemplates
{
    public static string PasswordReset(string name, string link, string logoUrl)
    {
        var safeName = HtmlEncoder.Default.Encode(name);
        var safeLink = HtmlEncoder.Default.Encode(link);
        var safeLogo = HtmlEncoder.Default.Encode(logoUrl);
        const string font = "font-family:Inter,-apple-system,Segoe UI,Roboto,Arial,sans-serif;";

        return $"""
<!doctype html>
<html lang="ru">
<head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"></head>
<body style="margin:0;padding:0;background:#f5f4f5;">
  <div style="display:none;max-height:0;overflow:hidden;">Ссылка для нового пароля действует 24 часа.</div>
  <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#f5f4f5;">
    <tr><td align="center" style="padding:40px 16px;">
      <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="max-width:440px;background:#ffffff;border:1px solid #e8e5e8;border-radius:16px;">
        <tr><td style="padding:32px;{font}">
          <img src="{safeLogo}" width="48" height="48" alt="Журнал успеваемости" style="display:block;border:0;">
          <h1 style="margin:24px 0 8px;font-size:22px;line-height:28px;font-weight:600;color:#362d35;">Восстановление пароля</h1>
          <p style="margin:0 0 24px;font-size:14px;line-height:22px;color:#655563;">{safeName}, здравствуйте! Мы получили запрос на смену пароля в журнале успеваемости. Нажмите кнопку и задайте новый.</p>
          <table role="presentation" width="100%" cellpadding="0" cellspacing="0">
            <tr><td align="center" bgcolor="#266aff" style="border-radius:8px;">
              <a href="{safeLink}" style="display:block;padding:12px 24px;font-size:14px;line-height:20px;font-weight:600;color:#ffffff;text-decoration:none;{font}">Задать новый пароль</a>
            </td></tr>
          </table>
          <p style="margin:24px 0 0;font-size:13px;line-height:20px;color:#938891;">Ссылка действует 24 часа. Если вы не запрашивали смену пароля, ничего не делайте: пароль останется прежним.</p>
          <div style="margin:24px 0 0;padding-top:16px;border-top:1px solid #e8e5e8;font-size:12px;line-height:18px;color:#938891;">Если кнопка не работает, откройте ссылку:<br><a href="{safeLink}" style="color:#266aff;word-break:break-all;">{safeLink}</a></div>
        </td></tr>
      </table>
    </td></tr>
  </table>
</body>
</html>
""";
    }

    public static string Notice(string title, string name, string text)
    {
        var safeTitle = HtmlEncoder.Default.Encode(title);
        var safeName = HtmlEncoder.Default.Encode(name);
        var safeText = HtmlEncoder.Default.Encode(text);
        const string font = "font-family:Inter,-apple-system,Segoe UI,Roboto,Arial,sans-serif;";

        return $"""
<!doctype html>
<html lang="ru">
<head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"></head>
<body style="margin:0;padding:0;background:#f5f4f5;">
  <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#f5f4f5;">
    <tr><td align="center" style="padding:40px 16px;">
      <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="max-width:440px;background:#ffffff;border:1px solid #e8e5e8;border-radius:16px;">
        <tr><td style="padding:32px;{font}">
          <h1 style="margin:0 0 8px;font-size:22px;line-height:28px;font-weight:600;color:#362d35;">{safeTitle}</h1>
          <p style="margin:0;font-size:14px;line-height:22px;color:#655563;">{safeName}, здравствуйте! {safeText}</p>
          <p style="margin:24px 0 0;font-size:12px;line-height:18px;color:#938891;">Уведомления можно отключить в профиле.</p>
        </td></tr>
      </table>
    </td></tr>
  </table>
</body>
</html>
""";
    }
}
