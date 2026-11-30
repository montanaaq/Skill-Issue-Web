namespace SkillIssue.Modules.Teams.Models;

public sealed record MyProject(
    int Id,
    string Name,
    string Description,
    string Role,
    string Status,
    int MemberCount,
    string[] Positions,
    int OpenPositionCount,
    int PendingApplicationCount
);

public sealed record IncomingApplication(
    int Id,
    int PositionId,
    string ApplicantName,
    string ApplicantEmail,
    ProjectContact[] Contacts,
    string Position,
    string? CoverLetter,
    string Status,
    string? ResolutionReason,
    DateTime CreatedAt,
    bool CanAccept,
    PositionMatch Match
);

public sealed record PositionMatch(
    IReadOnlyList<PositionSkillMatch> Skills,
    decimal? Percent = null
);

public sealed record PositionSkillMatch(
    string Name,
    short RequiredLevel,
    short Importance,
    short? CandidateLevel
);
