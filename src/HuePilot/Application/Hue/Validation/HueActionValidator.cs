using HuePilot.Application.Hue.Models;
using HuePilot.Application.Hue.Models.Intents;
using HuePilot.Application.Hue.Validation.Criteria;
using Microsoft.Extensions.Logging.Abstractions;

namespace HuePilot.Application.Hue.Validation;

/// <summary>
/// Constrains a model-proposed intent to supported Hue actions through deterministic validation criteria.
/// </summary>
public sealed class HueActionValidator
{
    private readonly IEnumerable<IHueActionBatchCriterion> _batchCriteria;
    private readonly IEnumerable<IHueActionCriterion> _criteria;
    private readonly ILogger<HueActionValidator> _logger;

    /// <summary>Creates a validator with the built-in criteria and no application logger.</summary>
    public HueActionValidator() : this(NullLogger<HueActionValidator>.Instance, CreateDefaultCriteria(),
        CreateDefaultBatchCriteria())
    {
    }

    /// <summary>Creates a validator with the built-in criteria.</summary>
    public HueActionValidator(ILogger<HueActionValidator> logger) : this(logger, CreateDefaultCriteria(),
        CreateDefaultBatchCriteria())
    {
    }

    /// <summary>Creates a validator with explicit criteria and no application logger.</summary>
    public HueActionValidator(IEnumerable<IHueActionCriterion> criteria) : this(NullLogger<HueActionValidator>.Instance,
        criteria, CreateDefaultBatchCriteria())
    {
    }

    /// <summary>Creates a validator with ordered validation criteria.</summary>
    public HueActionValidator(ILogger<HueActionValidator> logger, IEnumerable<IHueActionCriterion> criteria,
        IEnumerable<IHueActionBatchCriterion> batchCriteria)
    {
        _logger = logger;
        _criteria = criteria;
        _batchCriteria = batchCriteria;
    }

    /// <summary>Creates an executable action only when every criterion accepts the resolved intent.</summary>
    public bool TryCreate(TargetedHueIntent intent, HueResource target, out HueAction? action, out string error)
    {
        var context = new HueActionValidationContext(intent, target);
        foreach (var criterion in _criteria)
        {
            var failure = criterion.Validate(context);
            if (failure is not null)
            {
                return Reject(intent, target, failure, out action, out error);
            }
        }

        action = intent switch
        {
            TurnOnIntent => new HueAction(HueOperation.TurnOn, target),
            TurnOffIntent => new HueAction(HueOperation.TurnOff, target),
            SetBrightnessIntent brightness => new HueAction(HueOperation.SetBrightness, target,
                brightness.BrightnessPercent),
            SetColorIntent color => new HueAction(HueOperation.SetColor, target, Color: color.Color),
            ActivateSceneIntent => new HueAction(HueOperation.ActivateScene, target),
            GetStatusIntent => new HueAction(HueOperation.GetStatus, target),
            _ => null
        };
        if (action is null)
        {
            return Reject(intent, target,
                new HueActionValidationFailure("OperationUnsupported", "That action isn't supported."), out action,
                out error);
        }

        _logger.LogInformation("Action validation accepted {Operation} for {ResourceType} {ResourceId}",
            action.Operation, target.Type, target.Id);
        error = string.Empty;
        return true;
    }

    /// <summary>Creates actions only when every proposed action and the complete batch are valid.</summary>
    public bool TryCreate(IReadOnlyList<TargetedHueIntent> intents, IReadOnlyList<HueResource> resources,
        out IReadOnlyList<HueAction>? actions, out string error)
    {
        var validatedActions = new List<HueAction>(intents.Count);
        foreach (var intent in intents)
        {
            var matchingTargets = resources.Where(resource => resource.Id == intent.TargetResourceId).Take(2).ToArray();
            if (matchingTargets.Length != 1)
            {
                return RejectBatch(matchingTargets.Length == 0 ? "TargetMissing" : "TargetAmbiguous",
                    "That ID does not identify one requested Hue resource.", out actions, out error);
            }

            if (!TryCreate(intent, matchingTargets[0], out var action, out error))
            {
                actions = null;
                return false;
            }

            validatedActions.Add(action!);
        }

        var context = new HueActionBatchValidationContext(validatedActions);
        foreach (var criterion in _batchCriteria)
        {
            var failure = criterion.Validate(context);
            if (failure is not null)
            {
                return RejectBatch(failure.Category, failure.Message, out actions, out error);
            }
        }

        actions = validatedActions;
        error = string.Empty;
        return true;
    }

    private bool Reject(TargetedHueIntent intent, HueResource target, HueActionValidationFailure failure,
        out HueAction? action, out string error)
    {
        _logger.LogWarning("Action validation rejected {Operation} for {ResourceType} {ResourceId}: {Category}",
            intent.GetType().Name, target.Type, target.Id, failure.Category);
        action = null;
        error = failure.Message;
        return false;
    }

    private bool RejectBatch(string category, string message, out IReadOnlyList<HueAction>? actions, out string error)
    {
        _logger.LogWarning("Action batch validation rejected: {Category}", category);
        actions = null;
        error = message;
        return false;
    }

    private static IEnumerable<IHueActionCriterion> CreateDefaultCriteria()
    {
        return
        [
            new TargetMatchesIntentCriterion(), new BrightnessRangeCriterion(), new ColorCriterion(),
            new SupportedResourceTypeCriterion(), new SceneOperationCriterion()
        ];
    }

    private static IEnumerable<IHueActionBatchCriterion> CreateDefaultBatchCriteria()
    {
        return [new ConflictingTargetOperationBatchCriterion()];
    }
}