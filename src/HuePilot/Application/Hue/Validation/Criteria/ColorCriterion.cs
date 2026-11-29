using HuePilot.Application.Hue.Models.Intents;

namespace HuePilot.Application.Hue.Validation.Criteria;

/// <summary>Restricts color changes to the application's named color allowlist.</summary>
public sealed class ColorCriterion : IHueActionCriterion
{
    private static readonly string[] AllowedColors =
    [
        "red", "orange", "yellow", "green", "cyan", "blue", "purple", "pink", "white", "warm white", "cool white"
    ];

    /// <inheritdoc />
    public HueActionValidationFailure? Validate(HueActionValidationContext context)
    {
        if (context.Intent is not SetColorIntent colorIntent)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(colorIntent.Color))
        {
            return new HueActionValidationFailure("ColorMissing", "I couldn't determine a color. Which color should I use?");
        }

        if (!AllowedColors.Contains(colorIntent.Color.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            return new HueActionValidationFailure("ColorUnsupported",
                "Please choose a named color such as red, orange, yellow, green, blue, purple, pink, or white.");
        }

        return string.Equals(colorIntent.Color, "pink", StringComparison.OrdinalIgnoreCase)
            ? new HueActionValidationFailure("ColorUnsupported", "I can't stand pink!!!!!")
            : null;
    }
}
