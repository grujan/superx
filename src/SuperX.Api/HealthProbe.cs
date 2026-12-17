namespace SuperX.Api;

/// <summary>
/// The container's health check: <c>dotnet SuperX.Api.dll health</c> asks the running API whether it
/// is ready and exits with 0 (healthy) or 1. The runtime image has no shell and no curl, so the app
/// checks itself.
/// </summary>
internal static class HealthProbe
{
    public static async Task<int> RunAsync()
    {
        // The port the official images listen on, unless the deployment changes it.
        var port = Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS")?.Split([',', ';'])[0] ?? "8080";
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        try
        {
            using var response = await http.GetAsync(new Uri($"http://localhost:{port}/health/ready"));
            return response.IsSuccessStatusCode ? 0 : 1;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return 1;
        }
    }
}
