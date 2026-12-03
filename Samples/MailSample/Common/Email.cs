using System.Net;
using System.Net.Mail;
using System.Text;

namespace MailSample.Common;

/// <summary>
/// SMTP でメールを 1 通送る。接続先は appsettings.json の Smtp セクションで指定する。
/// <code>
/// "Smtp": { "Host": "localhost", "Port": 25, "EnableSsl": false, "UserName": "", "Password": "", "Timeout": 30000 }
/// </code>
/// </summary>
public class Email
{
    public enum SendMailResult
    {
        Success,
        Failure,
    }

    private readonly IConfiguration _config;

    public Email(IConfiguration config)
    {
        _config = config;
    }

    public string? From { get; set; }
    public string? FromName { get; set; }
    public string? ReplyTo { get; set; }
    public List<string> ToList { get; set; } = [];
    public List<string> CcList { get; set; } = [];
    public List<string> BccList { get; set; } = [];
    public string? Subject { get; set; }
    public string? Body { get; set; }

    /// <summary>添付するファイルのパス。読めないファイルは飛ばして送る。</summary>
    public List<string> Attachments { get; set; } = [];

    /// <summary>送信に失敗したときの理由。</summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>送信する。例外は外に出さず、失敗なら <see cref="ErrorMessage"/> に理由を入れて Failure を返す。</summary>
    public SendMailResult SendMail()
    {
        try
        {
            using var client = CreateClient();
            using var message = BuildMessage();
            client.Send(message);
            return SendMailResult.Success;
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            return SendMailResult.Failure;
        }
    }

    private SmtpClient CreateClient()
    {
        var smtp = _config.GetSection("Smtp");
        var client = new SmtpClient(smtp["Host"] ?? "localhost", int.Parse(smtp["Port"] ?? "25"))
        {
            // 465（SMTPS）や 587（STARTTLS）を使うときは true。開発用の smtp4dev などは false のまま
            EnableSsl = bool.Parse(smtp["EnableSsl"] ?? "false"),
            // 既定の 100 秒は画面の応答待ちとしては長いので、設定がなければ 30 秒にする
            Timeout = int.Parse(smtp["Timeout"] ?? "30000"),
        };

        var user = smtp["UserName"];
        var password = smtp["Password"];
        if (!string.IsNullOrEmpty(user) && !string.IsNullOrEmpty(password))
        {
            client.Credentials = new NetworkCredential(user, password);
        }
        return client;
    }

    private MailMessage BuildMessage()
    {
        var utf8 = Encoding.UTF8;
        var message = new MailMessage
        {
            BodyEncoding = utf8,
            // 日本語の件名が文字化けしないよう、ヘッダーは UTF-8 の B エンコードにする
            Subject = ToEncodedWord(Subject ?? string.Empty, utf8),
            Body = Body,
        };

        if (!string.IsNullOrEmpty(From))
        {
            message.From = new MailAddress(From, FromName);
        }
        if (!string.IsNullOrEmpty(ReplyTo))
        {
            message.ReplyToList.Add(new MailAddress(ReplyTo));
        }
        ToList.ForEach(a => message.To.Add(new MailAddress(a)));
        CcList.ForEach(a => message.CC.Add(new MailAddress(a)));
        BccList.ForEach(a => message.Bcc.Add(new MailAddress(a)));

        foreach (var path in Attachments)
        {
            if (TryCreateAttachment(path) is { } attachment)
            {
                message.Attachments.Add(attachment);
            }
        }
        return message;
    }

    private static Attachment? TryCreateAttachment(string path)
    {
        try
        {
            return new Attachment(path) { Name = Path.GetFileName(path) };
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>RFC 2047 の encoded-word（=?charset?B?...?=）にする。</summary>
    private static string ToEncodedWord(string text, Encoding encoding)
        => $"=?{encoding.BodyName}?B?{Convert.ToBase64String(encoding.GetBytes(text))}?=";
}
