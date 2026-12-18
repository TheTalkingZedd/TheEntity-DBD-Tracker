using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace TheEntity;

public static class DiscordWebhookClient
{
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(10)
    };

    public static async Task SendAsync(string webhookUrl, string message)
    {
        if (!Uri.TryCreate(webhookUrl, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            (uri.Host != "discord.com" && uri.Host != "discordapp.com") ||
            !uri.AbsolutePath.StartsWith("/api/webhooks/", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Enter a valid Discord webhook URL from discord.com.");
        }

        var payload = JsonSerializer.Serialize(new { content = message });
        using var request = new HttpRequestMessage(HttpMethod.Post, uri)
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json")
        };
        using var response = await Http.SendAsync(request);
        if (!response.IsSuccessStatusCode)
        {
            var responseBody = await response.Content.ReadAsStringAsync();
            var detail = string.IsNullOrWhiteSpace(responseBody) ? response.ReasonPhrase : responseBody;
            throw new InvalidOperationException($"Discord returned HTTP {(int)response.StatusCode} ({detail}).");
        }
    }
}
