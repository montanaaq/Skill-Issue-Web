using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace SkillIssue.IntegrationTests;

public sealed class ApiTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    [Fact]
    [Trait("Case", "Authentication.Registration.Success")]
    public async Task ShouldRegisterAPersistedUser()
    {
        using var client = fixture.CreateClient();
        string email = $"test-{Guid.NewGuid():N}@example.com";

        using var response = await client.PostAsJsonAsync(
            "api/user/signup",
            new
            {
                email,
                password = ApiFixture.Password,
                fullName = "Test User",
            }
        );

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        int userId = body.GetProperty("userId").GetInt32();

        Assert.True(userId > 0);

        await ApiFixture.SignInAsync(client, email);

        using var me = await client.GetAsync("api/user/me");

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);

        var user = await me.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(userId, user.GetProperty("userId").GetInt32());
        Assert.Equal(email, user.GetProperty("email").GetString());
        Assert.Equal("Test User", user.GetProperty("fullName").GetString());
        Assert.Equal("user", user.GetProperty("role").GetString());
        Assert.False(user.TryGetProperty("passwordHash", out _));
    }

    [Fact]
    [Trait("Case", "Authentication.Registration.DuplicateEmail")]
    public async Task ShouldRejectDuplicateEmailsIgnoringCase()
    {
        using var client = fixture.CreateClient();
        string email = await ApiFixture.RegisterAsync(client);

        using var response = await client.PostAsJsonAsync(
            "api/user/signup",
            new
            {
                email = email.ToUpperInvariant(),
                password = ApiFixture.Password,
                fullName = "Another User",
            }
        );

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("conflict", body.GetProperty("code").GetString());

        await ApiFixture.SignInAsync(client, email);

        using var me = await client.GetAsync("api/user/me");

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);

        var user = await me.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(email, user.GetProperty("email").GetString());
        Assert.Equal("Test User", user.GetProperty("fullName").GetString());
    }

    [Fact]
    [Trait("Case", "Authentication.SignIn.Success")]
    public async Task ShouldIssueAProtectedSessionCookie()
    {
        using var client = fixture.CreateClient();
        string email = await ApiFixture.RegisterAsync(client);

        using var response = await client.PostAsJsonAsync(
            "api/user/signin",
            new { email, password = ApiFixture.Password }
        );

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        string cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));

        Assert.Matches("^auth_session=[0-9a-f]{64};", cookie);
        Assert.Contains("HttpOnly", cookie);
        Assert.Contains("SameSite=Lax", cookie);
        Assert.Contains("Path=/", cookie);

        using var me = await client.GetAsync("api/user/me");

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [Fact]
    [Trait("Case", "Authentication.SignIn.InvalidPassword")]
    public async Task ShouldRejectIncorrectPasswords()
    {
        using var client = fixture.CreateClient();
        string email = await ApiFixture.RegisterAsync(client);

        using var response = await client.PostAsJsonAsync(
            "api/user/signin",
            new { email, password = "incorrect-password-123" }
        );

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("unauthorized", body.GetProperty("code").GetString());
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    [Trait("Case", "Authentication.SignOut.RevokeSession")]
    public async Task ShouldRevokeTheSessionOnSignOut()
    {
        using var client = fixture.CreateClient();
        string email = await ApiFixture.RegisterAsync(client);

        using var signIn = await client.PostAsJsonAsync(
            "api/user/signin",
            new { email, password = ApiFixture.Password }
        );

        Assert.Equal(HttpStatusCode.NoContent, signIn.StatusCode);

        string originalCookie = Assert.Single(signIn.Headers.GetValues("Set-Cookie")).Split(';')[0];

        using var response = await client.PostAsJsonAsync("api/user/signout", new { });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.StartsWith(
            "auth_session=;",
            Assert.Single(response.Headers.GetValues("Set-Cookie"))
        );

        using var anonymousMe = await client.GetAsync("api/user/me");

        Assert.Equal(HttpStatusCode.Unauthorized, anonymousMe.StatusCode);

        using var replay = fixture.CreateClient();
        replay.DefaultRequestHeaders.Add("Cookie", originalCookie);

        using var replayedMe = await replay.GetAsync("api/user/me");

        Assert.Equal(HttpStatusCode.Unauthorized, replayedMe.StatusCode);
    }

    [Theory]
    [InlineData("api/user/me")]
    [InlineData("api/teams/mine")]
    [Trait("Case", "Security.Authentication.Required")]
    public async Task ShouldRejectUnauthenticatedApiRequests(string path)
    {
        using var client = fixture.CreateClient();

        using var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("unauthorized", body.GetProperty("code").GetString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("https://other.example.com")]
    [Trait("Case", "Security.Csrf.RejectOrigin")]
    public async Task ShouldRejectMutationsWithoutTheApplicationOrigin(string? origin)
    {
        using var client = fixture.CreateClient(includeOrigin: false);
        string email = $"test-{Guid.NewGuid():N}@example.com";

        if (origin is not null)
        {
            client.DefaultRequestHeaders.Add("Origin", origin);
        }

        using var response = await client.PostAsJsonAsync(
            "api/user/signup",
            new
            {
                email,
                password = ApiFixture.Password,
                fullName = "Test User",
            }
        );

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("forbidden", body.GetProperty("code").GetString());

        using var allowedClient = fixture.CreateClient();

        using var registered = await allowedClient.PostAsJsonAsync(
            "api/user/signup",
            new
            {
                email,
                password = ApiFixture.Password,
                fullName = "Test User",
            }
        );

        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);

        var registeredUser = await registered.Content.ReadFromJsonAsync<JsonElement>();

        Assert.True(registeredUser.GetProperty("userId").GetInt32() > 0);
    }

    [Fact]
    [Trait("Case", "Teams.Creation.Success")]
    public async Task ShouldCreateATeamWithTheAuthorAsCaptain()
    {
        using var captain = fixture.CreateClient();
        await ApiFixture.SignInAsync(captain, await ApiFixture.RegisterAsync(captain));

        var (teamId, positionIds) = await ApiFixture.CreateTeamAsync(captain);

        var project = await ApiFixture.GetProjectAsync(captain, teamId);

        Assert.Equal("Captain", project.GetProperty("summary").GetProperty("role").GetString());
        Assert.Equal(
            "Integration test project",
            project.GetProperty("summary").GetProperty("name").GetString()
        );
        Assert.Equal(1, project.GetProperty("summary").GetProperty("memberCount").GetInt32());
        Assert.Equal(
            "Captain",
            Assert
                .Single(project.GetProperty("members").EnumerateArray())
                .GetProperty("role")
                .GetString()
        );
        Assert.Single(positionIds);
        Assert.Equal("Open", project.GetProperty("positions")[0].GetProperty("status").GetString());
    }

    [Fact]
    [Trait("Case", "Teams.Creation.Validation")]
    public async Task ShouldRejectInvalidTeamDetailsWithoutCreatingATeam()
    {
        using var captain = fixture.CreateClient();
        await ApiFixture.SignInAsync(captain, await ApiFixture.RegisterAsync(captain));

        using var response = await captain.PostAsJsonAsync(
            "api/teams",
            new
            {
                name = "",
                description = "",
                positions = Array.Empty<object>(),
            }
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("bad_request", body.GetProperty("code").GetString());
        Assert.Equal(
            ["name", "description", "positions"],
            body.GetProperty("errors")
                .EnumerateArray()
                .Select(error => error.GetProperty("field").GetString())
        );

        using var mine = await captain.GetAsync("api/teams/mine");

        Assert.Equal(HttpStatusCode.OK, mine.StatusCode);

        var projects = await mine.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Empty(projects.EnumerateArray());
    }

    [Fact]
    [Trait("Case", "Applications.Submission.Pending")]
    public async Task ShouldCreateAPendingApplication()
    {
        using var captain = fixture.CreateClient();
        using var applicant = fixture.CreateClient();
        await ApiFixture.SignInAsync(captain, await ApiFixture.RegisterAsync(captain));
        string email = await ApiFixture.RegisterAsync(applicant);
        await ApiFixture.SignInAsync(applicant, email);
        var (teamId, positionIds) = await ApiFixture.CreateTeamAsync(captain);

        using var response = await applicant.PostAsJsonAsync(
            $"api/teams/{teamId}/applications",
            new { positionId = positionIds[0], coverLetter = " I can help. " }
        );

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        int applicationId = body.GetProperty("applicationId").GetInt32();

        var project = await ApiFixture.GetProjectAsync(captain, teamId);
        var application = Assert.Single(
            project.GetProperty("incomingApplications").EnumerateArray()
        );

        Assert.Equal(applicationId, application.GetProperty("id").GetInt32());
        Assert.Equal(email, application.GetProperty("applicantEmail").GetString());
        Assert.Equal("pending", application.GetProperty("status").GetString());
        Assert.Equal("I can help.", application.GetProperty("coverLetter").GetString());
    }

    [Fact]
    [Trait("Case", "Applications.Submission.Captain")]
    public async Task ShouldRejectApplicationsFromTheCaptain()
    {
        using var captain = fixture.CreateClient();
        await ApiFixture.SignInAsync(captain, await ApiFixture.RegisterAsync(captain));
        var (teamId, positionIds) = await ApiFixture.CreateTeamAsync(captain);

        using var response = await captain.PostAsJsonAsync(
            $"api/teams/{teamId}/applications",
            new { positionId = positionIds[0] }
        );

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("conflict", body.GetProperty("code").GetString());

        var project = await ApiFixture.GetProjectAsync(captain, teamId);

        Assert.Empty(project.GetProperty("incomingApplications").EnumerateArray());
    }

    [Theory]
    [InlineData("accept", "accepted", "Filled", 2)]
    [InlineData("reject", "rejected", "Open", 1)]
    [Trait("Case", "Applications.Resolution.CaptainDecision")]
    public async Task ShouldApplyTheCaptainDecision(
        string decision,
        string expectedStatus,
        string positionStatus,
        int memberCount
    )
    {
        using var captain = fixture.CreateClient();
        using var applicant = fixture.CreateClient();
        await ApiFixture.SignInAsync(captain, await ApiFixture.RegisterAsync(captain));
        await ApiFixture.SignInAsync(applicant, await ApiFixture.RegisterAsync(applicant));
        var (teamId, positionIds) = await ApiFixture.CreateTeamAsync(captain);

        using var submitted = await applicant.PostAsJsonAsync(
            $"api/teams/{teamId}/applications",
            new { positionId = positionIds[0] }
        );

        Assert.Equal(HttpStatusCode.Created, submitted.StatusCode);

        var application = await submitted.Content.ReadFromJsonAsync<JsonElement>();
        int applicationId = application.GetProperty("applicationId").GetInt32();

        using var response = await captain.PostAsJsonAsync(
            $"api/teams/{teamId}/applications/{applicationId}",
            new { decision }
        );

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(applicationId, body.GetProperty("applicationId").GetInt32());

        var project = await ApiFixture.GetProjectAsync(captain, teamId);

        Assert.Equal(
            expectedStatus,
            Assert
                .Single(project.GetProperty("incomingApplications").EnumerateArray())
                .GetProperty("status")
                .GetString()
        );
        Assert.Equal(
            positionStatus,
            project.GetProperty("positions")[0].GetProperty("status").GetString()
        );
        Assert.Equal(memberCount, project.GetProperty("members").GetArrayLength());
        Assert.Equal(
            memberCount,
            project.GetProperty("summary").GetProperty("memberCount").GetInt32()
        );

        if (decision == "accept")
        {
            var memberProject = await ApiFixture.GetProjectAsync(applicant, teamId);

            Assert.Equal(
                "Member",
                memberProject.GetProperty("summary").GetProperty("role").GetString()
            );
        }
    }

    [Fact]
    [Trait("Case", "Applications.Submission.ExistingMember")]
    public async Task ShouldRejectApplicationsFromExistingMembers()
    {
        using var captain = fixture.CreateClient();
        using var applicant = fixture.CreateClient();
        await ApiFixture.SignInAsync(captain, await ApiFixture.RegisterAsync(captain));
        await ApiFixture.SignInAsync(applicant, await ApiFixture.RegisterAsync(applicant));
        var (teamId, positionIds) = await ApiFixture.CreateTeamAsync(captain, places: 2);

        using var submitted = await applicant.PostAsJsonAsync(
            $"api/teams/{teamId}/applications",
            new { positionId = positionIds[0] }
        );

        Assert.Equal(HttpStatusCode.Created, submitted.StatusCode);

        var application = await submitted.Content.ReadFromJsonAsync<JsonElement>();
        int applicationId = application.GetProperty("applicationId").GetInt32();

        using var accepted = await captain.PostAsJsonAsync(
            $"api/teams/{teamId}/applications/{applicationId}",
            new { decision = "accept" }
        );

        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);

        using var response = await applicant.PostAsJsonAsync(
            $"api/teams/{teamId}/applications",
            new { positionId = positionIds[1] }
        );

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("conflict", body.GetProperty("code").GetString());

        var project = await ApiFixture.GetProjectAsync(captain, teamId);

        Assert.Single(project.GetProperty("incomingApplications").EnumerateArray());
        Assert.Equal("Open", project.GetProperty("positions")[1].GetProperty("status").GetString());
    }
}
