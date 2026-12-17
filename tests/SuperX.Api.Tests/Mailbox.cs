using System.Net.Http.Json;

namespace SuperX.Api.Tests;

/// <summary>Reads the emails the app sent through Mailpit's API (https://mailpit.axllent.org/docs/api-v1/).</summary>
public sealed class Mailbox(HttpClient mailpit)
{
    public sealed record Email(string Subject, string Text, IReadOnlyList<Attachment> Attachments);

    public sealed record Attachment(string FileName, string ContentType, long Size);

    private sealed record SearchResult(List<MessageSummary> Messages);

    private sealed record MessageSummary(string ID);

    /// <summary>
    /// The one email sent to <paramref name="to"/> with this subject. Emails are sent before the
    /// API answers, but Mailpit may need a moment to store them.
    /// </summary>
    public async Task<Email> SingleAsync(string to, string subject)
    {
        var query = Uri.EscapeDataString($"to:\"{to}\" subject:\"{subject}\"");
        for (var attempt = 0; ; attempt++)
        {
            var result = await mailpit.GetFromJsonAsync<SearchResult>($"/api/v1/search?query={query}");
            if (result!.Messages.Count > 0 || attempt == 20)
            {
                var id = Assert.Single(result.Messages).ID;
                return (await mailpit.GetFromJsonAsync<Email>($"/api/v1/message/{id}"))!;
            }

            await Task.Delay(100);
        }
    }
}
