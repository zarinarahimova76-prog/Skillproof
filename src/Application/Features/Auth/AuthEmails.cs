using System.Net;

namespace SkillProof.Application.Features.Auth;

/// <summary>Тексты писем. Стили встроены в разметку: почтовые программы не читают внешние таблицы стилей.</summary>
internal static class AuthEmails
{
    public const string ResetSubject = "SkillProof: сброс пароля";
    public const string ConfirmSubject = "SkillProof: подтвердите e-mail";

    public static string Reset(string link) => Layout("Новый пароль",
        "Вы попросили сбросить пароль. Нажмите кнопку и придумайте новый. Ссылка действует 24 часа и сработает один раз.",
        "Задать новый пароль", link,
        "Если вы этого не просили, просто удалите письмо: пароль останется прежним.");

    public static string Confirm(string link) => Layout("Подтвердите e-mail",
        "Спасибо за регистрацию в SkillProof. Нажмите кнопку, чтобы подтвердить адрес.",
        "Подтвердить e-mail", link,
        "Если вы не регистрировались, просто удалите письмо.");

    private static string Layout(string title, string text, string button, string link, string note)
    {
        var href = WebUtility.HtmlEncode(link);
        return $"""
            <!doctype html><html lang="ru"><body style="margin:0;padding:32px 16px;background:#f4f1ea;font-family:Arial,sans-serif;color:#14211b">
            <div style="max-width:480px;margin:0 auto;padding:32px;background:#fffdf8;border:1px solid #dcd8cb;border-radius:12px">
            <p style="margin:0 0 24px;font-weight:bold;color:#2f6b4f">SkillProof</p>
            <h1 style="margin:0 0 12px;font-size:24px">{title}</h1>
            <p style="margin:0 0 24px;font-size:16px;line-height:1.5">{text}</p>
            <a href="{href}" style="display:inline-block;padding:14px 24px;background:#2f6b4f;color:#ffffff;text-decoration:none;border-radius:6px;font-weight:bold">{button}</a>
            <p style="margin:24px 0 0;font-size:13px;line-height:1.5;color:#5d6a63">Кнопка не работает? Скопируйте адрес в браузер:<br><span style="word-break:break-all">{href}</span></p>
            <p style="margin:16px 0 0;font-size:13px;line-height:1.5;color:#5d6a63">{note}</p>
            </div></body></html>
            """;
    }
}
