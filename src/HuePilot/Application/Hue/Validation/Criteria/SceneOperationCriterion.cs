using HuePilot.Application.Hue.Models;
using HuePilot.Application.Hue.Models.Intents;

namespace HuePilot.Application.Hue.Validation.Criteria;

/// <summary>Allows scene activation only for existing scene resources.</summary>
public sealed class SceneOperationCriterion : IHueActionCriterion
{
    /// <inheritdoc />
    public HueActionValidationFailure? Validate(HueActionValidationContext context)
    {
        var isScene = context.Target.Type == HueResourceType.Scene;
        if (context.Intent is ActivateSceneIntent && !isScene)
        {
            return new HueActionValidationFailure("SceneRequired", "Only an existing scene can be activated as a scene.");
        }

        return context.Intent is not ActivateSceneIntent && isScene
            ? new HueActionValidationFailure("SceneOperationUnsupported", "That operation can't be applied to a scene.")
            : null;
    }
}
