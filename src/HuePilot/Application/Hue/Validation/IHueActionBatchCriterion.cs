namespace HuePilot.Application.Hue.Validation;

/// <summary>Validates a complete proposed batch of individually valid Hue actions.</summary>
public interface IHueActionBatchCriterion
{
    /// <summary>Returns a failure when the complete batch is invalid; otherwise returns <see langword="null" />.</summary>
    HueActionValidationFailure? Validate(HueActionBatchValidationContext context);
}
