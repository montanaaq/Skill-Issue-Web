using System.Text.Json;
using Npgsql;

namespace SkillIssue.Modules;

internal static class NpgsqlExtensions
{
    private const string MissingDatabaseJson = "The database query did not return a JSON value.";

    public static async Task<T> ExecuteJsonAsync<T>(
        this NpgsqlCommand command,
        CancellationToken cancellationToken
    )
    {
        object? result = await command.ExecuteScalarAsync(cancellationToken);
        if (
            result is not string json
            || JsonSerializer.Deserialize<T>(json, JsonSerializerOptions.Web) is not T value
        )
        {
            throw new InvalidOperationException(MissingDatabaseJson);
        }

        return value;
    }

    public static async Task<T?> ExecuteNullableScalarAsync<T>(
        this NpgsqlCommand command,
        CancellationToken cancellationToken
    )
        where T : struct
    {
        object? result = await command.ExecuteScalarAsync(cancellationToken);
        return result is null or DBNull ? null : (T)result;
    }

    public static T? GetNullableFieldValue<T>(this NpgsqlDataReader reader, int ordinal)
        where T : struct
    {
        return reader.IsDBNull(ordinal) ? null : reader.GetFieldValue<T>(ordinal);
    }
}
