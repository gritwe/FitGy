using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;

namespace FitGy.Services;

public class AccountEmailOptions
{
    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string? From { get; set; }
    public string? PublicBaseUrl { get; set; }
}

public class AccountEmail(IOptions<AccountEmailOptions> options)
{
    private readonly AccountEmailOptions _options = options.Value;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_options.Host) &&
        MailAddress.TryCreate(_options.From, out _) &&
        Uri.TryCreate(_options.PublicBaseUrl, UriKind.Absolute, out var url) &&
        url.Scheme == Uri.UriSchemeHttps &&
        string.IsNullOrEmpty(url.Query) &&
        string.IsNullOrEmpty(url.Fragment) &&
        string.IsNullOrEmpty(url.UserInfo);

    public async Task SendAsync(string email, string subject, string path, string token,
        CancellationToken cancellationToken)
    {
        var link = CreateLink(path, email, token);
        using var message = new MailMessage(_options.From!, email, subject, link);
        using var client = new SmtpClient(_options.Host!, _options.Port) { EnableSsl = true };
        if (!string.IsNullOrWhiteSpace(_options.Username))
            client.Credentials = new NetworkCredential(_options.Username, _options.Password);

        await client.SendMailAsync(message, cancellationToken);
    }

    public string CreateLink(string path, string email, string token)
    {
        if (!IsConfigured)
            throw new InvalidOperationException(
                "Почта аккаунтов не настроена.");

        var baseUrl = _options.PublicBaseUrl!.TrimEnd('/');
        var accountUrl = new Uri(baseUrl).AbsolutePath.EndsWith("/account", StringComparison.Ordinal)
            ? baseUrl : baseUrl + "/account";
        return Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString(
            $"{accountUrl}/{path}",
            new Dictionary<string, string?>
            {
                ["email"] = email,
                ["token"] = token
            });
    }
}
