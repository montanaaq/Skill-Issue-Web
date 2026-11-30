namespace SkillIssue.Modules.Teams.Models;

public sealed record Project(
    MyProject Summary,
    ProjectMember[] Members,
    ProjectPosition[] Positions,
    IncomingApplication[]? IncomingApplications
);

public sealed record ProjectContact(string Network, string Url);

public sealed record ProjectMember(
    int Id,
    string Name,
    string Role,
    string[] Positions,
    string[] Skills,
    ProjectContact[] Contacts
);

public sealed record ProjectPosition(
    int Id,
    string Title,
    string? Description,
    string Status,
    string? MemberName,
    ProjectPositionSkill[] Skills
);

public sealed record ProjectPositionSkill(string Name, short RequiredLevel, short Importance);
