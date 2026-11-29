using HuePilot.Application.Hue.Models;
using HuePilot.Application.Hue.Models.Intents;

namespace HuePilot.Application.Hue.Validation;

/// <summary>Provides a model-proposed intent together with its resolved Hue resource to validation criteria.</summary>
public sealed record HueActionValidationContext(TargetedHueIntent Intent, HueResource Target);
