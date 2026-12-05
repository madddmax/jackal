using FluentValidation;
using JackalWebHost2.Controllers.Models.Map;
using JackalWebHost2.Models.Map;

namespace JackalWebHost2.Controllers.Validators;

public class CheckLandingRequestValidator : AbstractValidator<CheckLandingRequest>
{
    public CheckLandingRequestValidator()
    {
        RuleFor(x => x.MapId)
            .NotEmpty()
            .Must(IsMapIdOrSecretMapCode)
            .WithMessage("MapId must be a map number or a secret map code");

        RuleFor(x => x.MapSize)
            .NotEmpty()
            .Must(x => x is 5 or 7 or 9 or 11 or 13)
            .WithMessage("MapSize must be 5, 7, 9, 11 or 13");
    }

    private static bool IsMapIdOrSecretMapCode(string? mapId)
    {
        return int.TryParse(mapId, out _) || SecretMapUtils.TryParseNetGameId(mapId, out _);
    }
}