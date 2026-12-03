using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace SkillIssue.IntegrationTests;

public sealed class ServerTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    [Fact]
    [Trait("Case", "Server.Routing.Head")]
    public async Task ShouldReturnGetHeadersWithoutABodyForHeadRequests()
    {
        using var client = fixture.CreateClient();
        using var get = await client.GetAsync("api/teams/catalog");

        Assert.Equal(HttpStatusCode.OK, get.StatusCode);

        byte[] getBody = await get.Content.ReadAsByteArrayAsync();

        Assert.NotEmpty(getBody);

        using var request = new HttpRequestMessage(HttpMethod.Head, "api/teams/catalog");
        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(getBody.Length, response.Content.Headers.ContentLength);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    [Trait("Case", "Server.Routing.MethodNotAllowed")]
    public async Task ShouldReturnAllowedMethodsForUnsupportedRequests()
    {
        using var client = fixture.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Put, "api/teams/catalog");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        Assert.Equal(["DELETE", "GET", "HEAD"], response.Content.Headers.Allow);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("method_not_allowed", body.GetProperty("code").GetString());
    }

    [Fact]
    [Trait("Case", "Server.Routing.NotFoundRecovery")]
    public async Task ShouldHandleValidRequestsAfterAnUnknownRoute()
    {
        using var client = fixture.CreateClient();

        using var response = await client.GetAsync($"api/missing-{Guid.NewGuid():N}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("not_found", body.GetProperty("code").GetString());

        using var next = await client.GetAsync("api/teams/catalog");

        Assert.Equal(HttpStatusCode.OK, next.StatusCode);

        var catalog = await next.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(JsonValueKind.Array, catalog.GetProperty("skills").ValueKind);
        Assert.Equal(JsonValueKind.Array, catalog.GetProperty("categories").ValueKind);
    }

    [Fact]
    [Trait("Case", "Server.Templates.SignIn")]
    public async Task ShouldRenderTheSignInPageWithItsPartialsAndData()
    {
        using var client = fixture.CreateClient();

        using var response = await client.GetAsync("signin");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);

        string html = await response.Content.ReadAsStringAsync();

        Assert.Contains("<header class=\"site-header\">", html);
        Assert.Contains("<script type=\"importmap\">", html);
        Assert.Contains("href=\"/signin\" aria-current='page'>Sign in</a>", html);
        Assert.Contains("action=\"/api/user/signin\"", html);
        Assert.DoesNotContain("{{", html);
    }
}
