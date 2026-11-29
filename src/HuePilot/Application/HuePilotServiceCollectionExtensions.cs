using HuePilot.Application.Chat;
using HuePilot.Application.Hue;
using HuePilot.Application.Hue.Validation;
using HuePilot.Application.Hue.Validation.Criteria;
using HuePilot.Application.IntentParsing;

namespace HuePilot.Application;

/// <summary>Registers HuePilot application services and their infrastructure implementations.</summary>
public static class HuePilotServiceCollectionExtensions
{
    /// <summary>Adds the application services required by the HuePilot UI.</summary>
    public static IServiceCollection AddHuePilotServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<AiApproachState>();
        services.AddScoped<DynamicIntentParser>();
        services.AddScoped<IIntentParser>(provider => provider.GetRequiredService<DynamicIntentParser>());
        services.AddScoped<IAiCallDiagnostics>(provider => provider.GetRequiredService<DynamicIntentParser>());

        if (!string.IsNullOrWhiteSpace(configuration["Bridge:IpAddress"]) &&
            !string.IsNullOrWhiteSpace(configuration["Bridge:ApplicationKey"]))
        {
            services.AddScoped<IHueService, HueApiHueService>();
        }
        else
        {
            services.AddScoped<IHueService, DemoHueService>();
        }

        services.AddScoped<HueBridgeSetupService>();

        // add all the criteria
        services.AddScoped<IHueActionCriterion, TargetMatchesIntentCriterion>();
        services.AddScoped<IHueActionCriterion, BrightnessRangeCriterion>();
        services.AddScoped<IHueActionCriterion, ColorCriterion>();
        services.AddScoped<IHueActionCriterion, SupportedResourceTypeCriterion>();
        services.AddScoped<IHueActionCriterion, SceneOperationCriterion>();
        services.AddScoped<IHueActionBatchCriterion, ConflictingTargetOperationBatchCriterion>();

        services.AddScoped<HueActionValidator>();

        services.AddScoped<HueConversationService>();

        return services;
    }
}