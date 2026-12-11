namespace SouqSmart.Tests.S6;

/// <summary>A DELETE from a signed-in client must echo the CSRF token, like the SPA does.</summary>
internal static class S6TestSupport
{
    public static Task<HttpResponseMessage> DeleteAsync(HttpClient client, string url, string? csrf = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Delete, url);

        if (csrf is not null)
        {
            request.Headers.Add("X-CSRF-TOKEN", csrf);
        }

        return client.SendAsync(request);
    }
}
