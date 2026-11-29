using HuePilot.Application.Hue.Models.Intents;

namespace HuePilot.Application.Hue.Validation.Criteria;

/// <summary>Restricts brightness changes to the supported percentage range.</summary>
public sealed class BrightnessRangeCriterion : IHueActionCriterion
{
    /// <inheritdoc />
    public HueActionValidationFailure? Validate(HueActionValidationContext context)
    {
        return context.Intent is SetBrightnessIntent { BrightnessPercent: not (>= 1 and <= 100) }
            ? new HueActionValidationFailure("BrightnessOutOfRange",
                "Brightness must be a whole-number percentage from 1 to 100.")
            : null;
    }
}
