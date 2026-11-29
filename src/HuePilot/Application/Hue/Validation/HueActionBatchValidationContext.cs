using HuePilot.Application.Hue.Models;

namespace HuePilot.Application.Hue.Validation;

/// <summary>Provides all individually valid actions to criteria that enforce cross-action safety rules.</summary>
public sealed record HueActionBatchValidationContext(IReadOnlyList<HueAction> Actions);
