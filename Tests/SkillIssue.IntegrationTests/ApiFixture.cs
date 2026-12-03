using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using Npgsql;
using SkillIssue.Configuration;
using SkillIssue.Http;
using Xunit;

namespace SkillIssue.IntegrationTests;

public sealed class ApiFixture : IAsyncLifetime
{
    public const string Password = "correct-password-123";
    private const string ConnectionString =
        "Host=127.0.0.1;Port=25432;Database=skill_issue_tests;Username=skill_issue_tests;Password=skill_issue_tests;Timeout=5";
    private static readonly int AddressAlreadyInUse = new SocketException(
        (int)SocketError.AddressAlreadyInUse
    ).NativeErrorCode;
    private readonly CancellationTokenSource _cancellation = new();
    private readonly NpgsqlDataSource _dataSource = DatabaseSettings.CreateDataSource(
        ConnectionString
    );
    private readonly HttpClient _aiClient = new();
    private Task _serverTask = Task.CompletedTask;
    private Uri? _baseAddress;

    public Uri BaseAddress =>
        _baseAddress
        ?? throw new InvalidOperationException("The test HTTP server has not started.");

    public async Task InitializeAsync()
    {
        try
        {
            await using var connection = await _dataSource.OpenConnectionAsync();
        }
        catch (NpgsqlException exception)
        {
            throw new InvalidOperationException(
                "Test PostgreSQL database is unavailable. Run: docker compose -f compose.test.yaml up -d --wait",
                exception
            );
        }

        for (int attempt = 0; ; attempt++)
        {
            using var portReservation = new TcpListener(IPAddress.Loopback, 0);
            portReservation.Start();
            int port = ((IPEndPoint)portReservation.LocalEndpoint).Port;
            var address = new Uri($"http://127.0.0.1:{port}/");
            var settings = new AppSettings(address.AbsoluteUri, ConnectionString);
            var server = new HttpServer(
                settings.Url,
                Program.CreatePipeline(settings, _dataSource, _aiClient)
            );
            portReservation.Stop();

            var serverTask = server.RunAsync(_cancellation.Token);
            if (serverTask.IsCompleted)
            {
                try
                {
                    await serverTask;
                }
                catch (HttpListenerException exception)
                    when (exception.ErrorCode == AddressAlreadyInUse && attempt < 2)
                {
                    continue;
                }

                throw new InvalidOperationException("The test HTTP server stopped during startup.");
            }

            _baseAddress = address;
            _serverTask = serverTask;
            return;
        }
    }

    public HttpClient CreateClient(bool includeOrigin = true)
    {
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            BaseAddress = BaseAddress,
            Timeout = TimeSpan.FromSeconds(10),
        };
        if (includeOrigin)
        {
            client.DefaultRequestHeaders.Add(
                "Origin",
                BaseAddress.GetLeftPart(UriPartial.Authority)
            );
        }

        return client;
    }

    public static async Task<string> RegisterAsync(HttpClient client)
    {
        string email = $"test-{Guid.NewGuid():N}@example.com";
        using var response = await client.PostAsJsonAsync(
            "api/user/signup",
            new
            {
                email,
                password = Password,
                fullName = "Test User",
            }
        );
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return email;
    }

    public static async Task SignInAsync(HttpClient client, string email)
    {
        using var response = await client.PostAsJsonAsync(
            "api/user/signin",
            new { email, password = Password }
        );
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    public static async Task<(int TeamId, int[] PositionIds)> CreateTeamAsync(
        HttpClient captain,
        int places = 1
    )
    {
        using var catalogResponse = await captain.GetAsync("api/teams/catalog");
        Assert.Equal(HttpStatusCode.OK, catalogResponse.StatusCode);
        var catalog = await catalogResponse.Content.ReadFromJsonAsync<JsonElement>();
        int categoryId = catalog.GetProperty("categories")[0].GetProperty("id").GetInt32();
        int skillId = catalog.GetProperty("skills")[0].GetProperty("id").GetInt32();

        using var response = await captain.PostAsJsonAsync(
            "api/teams",
            new
            {
                name = "Integration test project",
                description = "Build a team finder.",
                positions = new[]
                {
                    new
                    {
                        title = "Developer",
                        categoryId,
                        count = places,
                        includeCaptain = false,
                        skills = new[]
                        {
                            new
                            {
                                skillId,
                                requiredLevel = 1,
                                importance = 2,
                            },
                        },
                    },
                },
            }
        );
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        int teamId = body.GetProperty("teamId").GetInt32();
        var project = await GetProjectAsync(captain, teamId);
        int[] positionIds = project
            .GetProperty("positions")
            .EnumerateArray()
            .Select(position => position.GetProperty("id").GetInt32())
            .ToArray();
        return (teamId, positionIds);
    }

    public static async Task<JsonElement> GetProjectAsync(HttpClient client, int teamId)
    {
        using var response = await client.GetAsync($"api/teams/{teamId}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public async Task DisposeAsync()
    {
        try
        {
            await _cancellation.CancelAsync();
            await _serverTask;
        }
        finally
        {
            _aiClient.Dispose();
            await _dataSource.DisposeAsync();
            _cancellation.Dispose();
        }
    }
}
