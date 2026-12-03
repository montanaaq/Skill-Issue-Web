using SkillIssue.Modules.Teams.Models;
using SkillIssue.Modules.Teams.Validators;
using Xunit;

namespace SkillIssue.UnitTests;

public sealed class TeamValidatorTests
{
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(20, true)]
    [InlineData(21, false)]
    public void ShouldEnforceTeamPlaceLimits(int count, bool valid)
    {
        var request = new CreateTeamRequest
        {
            Name = "Test project",
            Description = "Build a team finder.",
            Positions =
            [
                new()
                {
                    Title = "Developer",
                    CategoryId = 1,
                    Count = count,
                    Skills =
                    [
                        new()
                        {
                            SkillId = 1,
                            RequiredLevel = 1,
                            Importance = 2,
                        },
                    ],
                },
            ],
        };

        Assert.Equal(valid, new CreateTeamRequestValidator().Validate(request).IsValid);
    }

    [Fact]
    public void ShouldRejectMissingTeamDetailsAndPositions()
    {
        var result = new CreateTeamRequestValidator().Validate(new CreateTeamRequest());

        Assert.False(result.IsValid);
        Assert.Equal(
            ["Name", "Description", "Positions"],
            result.Errors.Select(error => error.PropertyName)
        );
    }

    [Theory]
    [InlineData(10, 0, true)]
    [InlineData(11, 0, false)]
    [InlineData(1, 1, true)]
    [InlineData(1, 2, false)]
    public void ShouldLimitTotalPlacesAndCaptainAssignments(
        int count,
        int captainAssignments,
        bool valid
    )
    {
        var request = new CreateTeamRequest
        {
            Name = "Test project",
            Description = "Build a team finder.",
            Positions = Enumerable
                .Range(1, 2)
                .Select(index => new CreateTeamPositionRequest
                {
                    Title = "Developer",
                    CategoryId = 1,
                    Count = count,
                    IncludeCaptain = index <= captainAssignments,
                    Skills =
                    [
                        new()
                        {
                            SkillId = 1,
                            RequiredLevel = 1,
                            Importance = 2,
                        },
                    ],
                })
                .ToArray(),
        };

        Assert.Equal(valid, new CreateTeamRequestValidator().Validate(request).IsValid);
    }

    [Theory]
    [InlineData(0, 1, 1, false)]
    [InlineData(1, 0, 1, false)]
    [InlineData(1, 1, 0, false)]
    [InlineData(1, 1, 1, true)]
    [InlineData(1, 3, 3, true)]
    [InlineData(1, 4, 1, false)]
    [InlineData(1, 1, 4, false)]
    public void ShouldValidateRequiredSkillIdsLevelsAndImportance(
        int id,
        short level,
        short importance,
        bool valid
    )
    {
        var request = new CreateTeamRequest
        {
            Name = "Test project",
            Description = "Build a team finder.",
            Positions =
            [
                new()
                {
                    Title = "Developer",
                    CategoryId = 1,
                    Count = 1,
                    Skills =
                    [
                        new()
                        {
                            SkillId = id,
                            RequiredLevel = level,
                            Importance = importance,
                        },
                    ],
                },
            ],
        };

        Assert.Equal(valid, new CreateTeamRequestValidator().Validate(request).IsValid);
    }

    [Fact]
    public void ShouldRejectDuplicateRequiredSkills()
    {
        var request = new CreateTeamRequest
        {
            Name = "Test project",
            Description = "Build a team finder.",
            Positions =
            [
                new()
                {
                    Title = "Developer",
                    CategoryId = 1,
                    Count = 1,
                    Skills =
                    [
                        new()
                        {
                            SkillId = 1,
                            RequiredLevel = 1,
                            Importance = 2,
                        },
                        new()
                        {
                            SkillId = 1,
                            RequiredLevel = 2,
                            Importance = 1,
                        },
                    ],
                },
            ],
        };

        Assert.False(new CreateTeamRequestValidator().Validate(request).IsValid);
    }

    [Theory]
    [InlineData("Name", 120, true)]
    [InlineData("Name", 121, false)]
    [InlineData("Description", 5000, true)]
    [InlineData("Description", 5001, false)]
    [InlineData("Positions[0].Title", 120, true)]
    [InlineData("Positions[0].Title", 121, false)]
    public void ShouldEnforceTeamTextLimits(string field, int length, bool valid)
    {
        var request = new CreateTeamRequest
        {
            Name = field == "Name" ? new string('a', length) : "Test project",
            Description = field == "Description" ? new string('a', length) : "Build a team finder.",
            Positions =
            [
                new()
                {
                    Title = field == "Positions[0].Title" ? new string('a', length) : "Developer",
                    CategoryId = 1,
                    Count = 1,
                    Skills =
                    [
                        new()
                        {
                            SkillId = 1,
                            RequiredLevel = 1,
                            Importance = 2,
                        },
                    ],
                },
            ],
        };

        var result = new CreateTeamRequestValidator().Validate(request);

        Assert.Equal(valid, result.IsValid);
        if (!valid)
        {
            Assert.Equal(field, Assert.Single(result.Errors).PropertyName);
        }
    }

    [Theory]
    [InlineData(null, 1, "Positions[0].Title")]
    [InlineData("", 1, "Positions[0].Title")]
    [InlineData("Developer", 0, "Positions[0].CategoryId")]
    [InlineData("Developer", -1, "Positions[0].CategoryId")]
    public void ShouldRejectMissingPositionTitlesAndInvalidCategories(
        string? title,
        int categoryId,
        string field
    )
    {
        var request = new CreateTeamRequest
        {
            Name = "Test project",
            Description = "Build a team finder.",
            Positions =
            [
                new()
                {
                    Title = title,
                    CategoryId = categoryId,
                    Count = 1,
                    Skills =
                    [
                        new()
                        {
                            SkillId = 1,
                            RequiredLevel = 1,
                            Importance = 2,
                        },
                    ],
                },
            ],
        };

        var result = new CreateTeamRequestValidator().Validate(request);

        Assert.False(result.IsValid);
        Assert.Equal(field, Assert.Single(result.Errors).PropertyName);
    }

    [Fact]
    public void ShouldRejectNullPositionEntries()
    {
        var request = new CreateTeamRequest
        {
            Name = "Test project",
            Description = "Build a team finder.",
            Positions = [null!],
        };

        var result = new CreateTeamRequestValidator().Validate(request);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == "Positions[0]");
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(0, false)]
    [InlineData(20, true)]
    [InlineData(21, false)]
    public void ShouldValidateRequiredSkillCollections(int? count, bool valid)
    {
        var request = new CreateTeamRequest
        {
            Name = "Test project",
            Description = "Build a team finder.",
            Positions =
            [
                new()
                {
                    Title = "Developer",
                    CategoryId = 1,
                    Count = 1,
                    Skills = count is null
                        ? null
                        : Enumerable
                            .Range(1, count.Value)
                            .Select(id => new CreateTeamSkillRequest
                            {
                                SkillId = id,
                                RequiredLevel = 1,
                                Importance = 2,
                            })
                            .ToArray(),
                },
            ],
        };

        var result = new CreateTeamRequestValidator().Validate(request);

        Assert.Equal(valid, result.IsValid);
        if (!valid)
        {
            Assert.All(
                result.Errors,
                error => Assert.Equal("Positions[0].Skills", error.PropertyName)
            );
        }
    }

    [Fact]
    public void ShouldRejectNullRequiredSkills()
    {
        var request = new CreateTeamRequest
        {
            Name = "Test project",
            Description = "Build a team finder.",
            Positions =
            [
                new()
                {
                    Title = "Developer",
                    CategoryId = 1,
                    Count = 1,
                    Skills = [null!],
                },
            ],
        };

        var result = new CreateTeamRequestValidator().Validate(request);

        Assert.False(result.IsValid);
        Assert.Equal("Positions[0].Skills", Assert.Single(result.Errors).PropertyName);
    }

    [Theory]
    [InlineData(2000, true)]
    [InlineData(2001, false)]
    public void ShouldLimitApplicationCoverLetters(int length, bool valid)
    {
        var request = new CreateApplicationRequest
        {
            TeamId = 1,
            PositionId = 1,
            CoverLetter = new string('a', length),
        };

        Assert.Equal(valid, new CreateApplicationRequestValidator().Validate(request).IsValid);
    }

    [Theory]
    [InlineData(1, 1, null, true)]
    [InlineData(0, 1, null, false)]
    [InlineData(1, 0, null, false)]
    [InlineData(1, 1, "letter\0", false)]
    public void ShouldValidateApplicationTargetsAndRejectNullCharacters(
        int teamId,
        int positionId,
        string? letter,
        bool valid
    )
    {
        var request = new CreateApplicationRequest
        {
            TeamId = teamId,
            PositionId = positionId,
            CoverLetter = letter,
        };

        Assert.Equal(valid, new CreateApplicationRequestValidator().Validate(request).IsValid);
    }
}
