namespace HuePilot.Application.Hue.Validation;

/// <summary>Validates one resolved Hue action proposal.</summary>
public interface IHueActionCriterion
{
    /// <summary>Returns a failure when the proposal is invalid; otherwise returns <see langword="null" />.</summary>
    HueActionValidationFailure? Validate(HueActionValidationContext context);
}
