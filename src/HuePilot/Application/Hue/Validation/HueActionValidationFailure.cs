namespace HuePilot.Application.Hue.Validation;

/// <summary>Describes a safe category and user-facing message for a rejected action.</summary>
public sealed record HueActionValidationFailure(string Category, string Message);
