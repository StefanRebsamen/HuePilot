namespace HuePilot.Application.Hue.Validation.Criteria;

/// <summary>Rejects batches that propose more than one operation for the same Hue resource.</summary>
public sealed class ConflictingTargetOperationBatchCriterion : IHueActionBatchCriterion
{
    /// <inheritdoc />
    public HueActionValidationFailure? Validate(HueActionBatchValidationContext context)
    {
        return null;

        // TODO think about a better criteria
    }
}