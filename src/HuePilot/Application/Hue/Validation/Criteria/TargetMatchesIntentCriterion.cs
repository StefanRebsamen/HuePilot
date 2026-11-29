namespace HuePilot.Application.Hue.Validation.Criteria;

/// <summary>Ensures the resolved resource is the exact resource requested by the intent.</summary>
public sealed class TargetMatchesIntentCriterion : IHueActionCriterion
{
    /// <inheritdoc />
    public HueActionValidationFailure? Validate(HueActionValidationContext context)
    {
        return context.Target.Id == Guid.Empty || context.Target.Id != context.Intent.TargetResourceId
            ? new HueActionValidationFailure("TargetMismatch", "That ID does not identify the requested Hue resource.")
            : null;
    }
}
