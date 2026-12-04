using Npgsql;
using SkillIssue.Modules.Teams.Models;

namespace SkillIssue.Modules.Teams.Services;

public sealed class TeamCatalogCache(NpgsqlDataSource dataSource)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);
    private readonly Lock _lock = new();
    private Task<TeamCatalog>? _catalog;
    private DateTime _expiresAt;

    public Task<TeamCatalog> GetAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_lock)
        {
            if (
                _catalog is null
                || _catalog.IsFaulted
                || _catalog.IsCanceled
                || DateTime.UtcNow >= _expiresAt
            )
            {
                _catalog = LoadAsync(cancellationToken);
                _expiresAt = DateTime.UtcNow.Add(Lifetime);
            }

            return _catalog.WaitAsync(cancellationToken);
        }
    }

    public void Invalidate()
    {
        lock (_lock)
        {
            _catalog = null;
        }
    }

    private async Task<TeamCatalog> LoadAsync(CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(
            "SELECT * FROM public.get_team_catalog()"
        );
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var skills = new List<CatalogSkill>();
        var categories = new List<CatalogCategory>();

        while (await reader.ReadAsync(cancellationToken))
        {
            int id = reader.GetInt32(1);
            string name = reader.GetString(2);
            if (reader.GetString(0) == "skill")
            {
                skills.Add(
                    new CatalogSkill(id, name, reader.GetInt32(3), reader.GetFieldValue<int[]>(4))
                );
            }
            else
            {
                categories.Add(new CatalogCategory(id, name));
            }
        }

        return new TeamCatalog(skills, categories);
    }
}
