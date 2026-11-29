using FluentValidation;
using SkillIssue.Modules.Teams.Models;

namespace SkillIssue.Modules.Teams.Validators;

public sealed class SuggestTeamRequestValidator : AbstractValidator<SuggestTeamRequest>
{
    public SuggestTeamRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(request => request.Name).NotEmpty().MaximumLength(120);
        RuleFor(request => request.Description).NotEmpty().MaximumLength(5000);
    }
}
