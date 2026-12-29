using System.Net;

namespace SuperX.Api.Tests;

/// <summary>The probes Docker uses to decide whether the API is up.</summary>
[Collection(nameof(ShopApiCollection))]
public class HealthTests(ShopApiFactory factory) : ApiTestBase(factory)
{
    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task The_probes_answer_without_signing_in(string path)
    {
        var response = await Http.GetAsync(new Uri(path, UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }
}
