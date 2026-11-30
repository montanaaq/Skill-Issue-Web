using System.Text.Json;
using SkillIssue.Http.Errors;
using SkillIssue.Modules.Teams.Models;

namespace SkillIssue.Modules.Teams.Services.Ai;

public sealed class MatchExplanationService(AiClient client)
{
    private static readonly JsonElement _schema = JsonSerializer.Deserialize<JsonElement>(
        """
        {
          "type": "object",
          "additionalProperties": false,
          "required": ["explanation"],
          "properties": { "explanation": { "type": "string" } }
        }
        """
    );

    public async Task<string> ExplainAsync(
        ProjectRecommendation recommendation,
        CancellationToken cancellationToken
    )
    {
        var result = await client.CompleteAsync<MatchExplanation>(
            "match_explanation",
            _schema,
            """
            Explain this position's skill match to the candidate in one or two short English
            sentences. Use only the supplied facts. A null candidate level means the skill is
            absent from the profile. Mention the strongest matches and any important gaps.
            Do not infer experience, promise acceptance, or recalculate the score.
            """,
            new { recommendation.Percent, recommendation.Skills },
            cancellationToken
        );

        if (result.Explanation?.Trim() is not { Length: > 0 and <= 800 } explanation)
        {
            Console.Error.WriteLine(TeamErrorMessages.LlmResponseInvalid);
            throw new HttpException(ApiError.ProjectAiUnavailable);
        }

        return explanation;
    }

    private sealed record MatchExplanation(string? Explanation);
}
