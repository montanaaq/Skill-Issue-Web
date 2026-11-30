using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using SkillIssue.Http.Errors;

namespace SkillIssue.Modules.Teams.Services.Ai;

public sealed class AiClient(HttpClient client, string? apiKey, string? endpoint, string? model)
{
    public async Task<T> CompleteAsync<T>(
        string name,
        JsonElement schema,
        string instructions,
        object input,
        CancellationToken cancellationToken
    )
        where T : class
    {
        if (
            string.IsNullOrWhiteSpace(apiKey)
            || string.IsNullOrWhiteSpace(model)
            || !Uri.TryCreate(endpoint, UriKind.Absolute, out var url)
            || url.Scheme != Uri.UriSchemeHttps
            || url.UserInfo.Length != 0
        )
        {
            Console.Error.WriteLine(TeamErrorMessages.LlmConfigurationInvalid);
            throw new HttpException(ApiError.ProjectAiUnavailable);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("SkillIssue", "1.0"));
        request.Content = JsonContent.Create(
            new
            {
                model,
                max_completion_tokens = 4096,
                messages = new[]
                {
                    new { role = "system", content = instructions },
                    new
                    {
                        role = "user",
                        content = JsonSerializer.Serialize(input, JsonSerializerOptions.Web),
                    },
                },
                response_format = new
                {
                    type = "json_schema",
                    json_schema = new
                    {
                        name,
                        strict = true,
                        schema,
                    },
                },
            }
        );

        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                Console.Error.WriteLine(
                    TeamErrorMessages.LlmRequestRejected,
                    (int)response.StatusCode
                );
                throw new HttpException(ApiError.ProjectAiUnavailable);
            }

            var envelope = await response.Content.ReadFromJsonAsync<Completion>(
                cancellationToken: cancellationToken
            );
            if (
                envelope?.Choices?.FirstOrDefault()
                is not { FinishReason: "stop", Message.Content: { } content }
            )
            {
                Console.Error.WriteLine(TeamErrorMessages.LlmResponseInvalid);
                throw new HttpException(ApiError.ProjectAiUnavailable);
            }

            return JsonSerializer.Deserialize<T>(content, JsonSerializerOptions.Web)
                ?? throw new JsonException(TeamErrorMessages.LlmResponseInvalid);
        }
        catch (Exception exception)
            when (exception is JsonException or HttpRequestException
                || exception is OperationCanceledException
                    && !cancellationToken.IsCancellationRequested
            )
        {
            Console.Error.WriteLine(exception);
            throw new HttpException(ApiError.ProjectAiUnavailable, innerException: exception);
        }
    }

    private sealed record Completion(Choice[]? Choices);

    private sealed record Choice(
        [property: JsonPropertyName("finish_reason")] string? FinishReason,
        Message? Message
    );

    private sealed record Message(string? Content);
}
