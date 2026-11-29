using HuePilot.Application.Hue.Models;

namespace HuePilot.Application.Hue.Validation.Criteria;

/// <summary>Restricts actions to Hue resource types supported by the application.</summary>
public sealed class SupportedResourceTypeCriterion : IHueActionCriterion
{
    /// <inheritdoc />
    public HueActionValidationFailure? Validate(HueActionValidationContext context)
    {
        return context.Target.Type is not (HueResourceType.Room or HueResourceType.Zone or HueResourceType.Light or HueResourceType.Scene)
            ? new HueActionValidationFailure("ResourceTypeUnsupported", "That Hue resource type isn't supported.")
            : null;
    }
}
