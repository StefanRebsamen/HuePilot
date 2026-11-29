using HueApi;
using HueApi.Models;
using HueApi.Models.Requests;
using HuePilot.Application.Hue.Models;
using Microsoft.Extensions.Logging.Abstractions;
using AppHueResource = HuePilot.Application.Hue.Models.HueResource;

namespace HuePilot.Application.Hue;

/// <summary>Production Hue service adapter backed by the local Hue Bridge v2 API.</summary>
/// <param name="configuration">Configuration containing Bridge address and application key secrets.</param>
/// <param name="logger">The sanitized Bridge lifecycle logger.</param>
public sealed class HueApiHueService(IConfiguration configuration, ILogger<HueApiHueService>? logger = null)
    : IHueService
{
    private readonly string _applicationKey = configuration["Bridge:ApplicationKey"] ?? "";
    private readonly string _bridgeIp = configuration["Bridge:IpAddress"] ?? "";
    private readonly ILogger<HueApiHueService> _logger = logger ?? NullLogger<HueApiHueService>.Instance;

    /// <summary>Indicates whether both required Bridge settings are present.</summary>
    public bool IsConfigured => !string.IsNullOrWhiteSpace(_bridgeIp) && !string.IsNullOrWhiteSpace(_applicationKey);

    /// <inheritdoc />
    public async Task<IReadOnlyList<AppHueResource>> GetResourcesAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Bridge resource discovery started");
        var api = CreateApi();
        var lights = await api.Light.GetAllAsync();
        var rooms = await api.Room.GetAllAsync();
        var zones = await api.Zone.GetAllAsync();
        var scenes = await api.Scene.GetAllAsync();
        // Room/zone membership points through devices, so the mapper also needs device service links.
        var devices = await api.Device.GetAllAsync();

        var resources = HueResourceMapper.Map(lights.Data, rooms.Data, zones.Data, scenes.Data, devices.Data);
        _logger.LogInformation("Bridge resource discovery completed with {ResourceCount} resources", resources.Count);
        return resources;
    }

    /// <inheritdoc />
    public async Task<HueStatus> GetStatusAsync(AppHueResource resource, CancellationToken cancellationToken = default)
    {
        var api = CreateApi();
        if (resource.Type == HueResourceType.Light)
        {
            var light = (await api.Light.GetAllAsync()).Data.Single(x => x.Id == resource.Id);
            var brightness = light.Dimming?.Brightness;
            var xy = light.Color?.Xy;
            return new HueStatus(resource.Id, resource.Name, resource.Type, light.On.IsOn,
                brightness is null ? null : (int)Math.Round(brightness.Value), xy?.X, xy?.Y);
        }

        if (resource.Type is HueResourceType.Room or HueResourceType.Zone)
        {
            var groupedLightId = await FindGroupedLightIdAsync(api, resource.Id, resource.Type);
            if (groupedLightId is null)
            {
                throw new InvalidOperationException(
                    $"Hue Bridge did not return a grouped light for {resource.Type} ‘{resource.Name}’.");
            }

            var groupedLight = (await api.GroupedLight.GetAllAsync()).Data.Single(x => x.Id == groupedLightId.Value);
            var brightness = groupedLight.Dimming?.Brightness;
            return new HueStatus(resource.Id, resource.Name, resource.Type, groupedLight.On.IsOn,
                brightness is null ? null : (int)Math.Round(brightness.Value));
        }

        throw new InvalidOperationException("Hue status can only be reported for lights, rooms, and zones.");
    }

    /// <inheritdoc />
    public async Task ExecuteAsync(HueAction action, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Bridge action started {Operation} for {ResourceType} {ResourceId}", action.Operation,
            action.Target.Type, action.Target.Id);
        var api = CreateApi();
        var resources = await GetResourcesAsync(cancellationToken);
        var current = resources.SingleOrDefault(x => x.Id == action.Target.Id && x.Type == action.Target.Type);
        if (current is null)
        {
            throw new InvalidOperationException("That Hue resource is no longer available. Please try again.");
        }

        switch (action.Operation)
        {
            case HueOperation.ActivateScene:
                if (current.Type != HueResourceType.Scene)
                {
                    throw new InvalidOperationException("Only an existing scene can be activated.");
                }

                await api.Scene.UpdateAsync(current.Id,
                    new UpdateScene { Recall = new Recall { Action = SceneRecallAction.active } });
                _logger.LogInformation("Bridge action completed {Operation} for {ResourceType} {ResourceId}",
                    action.Operation, current.Type, current.Id);
                break;
            case HueOperation.TurnOn:
            case HueOperation.TurnOff:
            case HueOperation.SetBrightness:
            case HueOperation.SetColor:
                if (current.Type == HueResourceType.Light)
                {
                    await api.Light.UpdateAsync(current.Id, BuildLightUpdate(action));
                    _logger.LogInformation("Bridge action completed {Operation} for {ResourceType} {ResourceId}",
                        action.Operation, current.Type, current.Id);
                    break;
                }

                if (current.Type is HueResourceType.Room or HueResourceType.Zone)
                {
                    var groupedLightId = await FindGroupedLightIdAsync(api, current.Id, current.Type);

                    if (groupedLightId is null)
                    {
                        throw new InvalidOperationException(
                            $"Hue Bridge did not return a grouped light owned by {current.Type} ‘{current.Name}’.");
                    }

                    await api.GroupedLight.UpdateAsync(groupedLightId.Value, BuildGroupedUpdate(action));
                    _logger.LogInformation("Bridge action completed {Operation} for {ResourceType} {ResourceId}",
                        action.Operation, current.Type, current.Id);
                    break;
                }

                throw new InvalidOperationException("That action cannot be applied to this Hue resource.");
            default:
                throw new InvalidOperationException("That Hue operation is not allowed.");
        }
    }

    private LocalHueApi CreateApi()
    {
        if (!IsConfigured)
        {
            throw new InvalidOperationException(
                "Hue Bridge is not configured. Visit /setup to pair a Bridge and add its settings as user secrets.");
        }

        return new LocalHueApi(_bridgeIp, _applicationKey);
    }

    private static async Task<Guid?> FindGroupedLightIdAsync(LocalHueApi api, Guid groupId, HueResourceType groupType)
    {
        if (groupType == HueResourceType.Room)
        {
            var room = (await api.Room.GetAllAsync()).Data.Single(x => x.Id == groupId);
            IReadOnlyList<ResourceIdentifier> groupedServices = room.GroupedServices;

            var configuredId = groupedServices.FirstOrDefault(x =>
                    x.Rtype.Equals(HueResourceType.GroupedLight.ToHueV2WireType(), StringComparison.OrdinalIgnoreCase))
                ?.Rid;
            if (configuredId is not null)
            {
                return configuredId;
            }
        }

        var groupedLights = await api.GroupedLight.GetAllAsync();
        return HueRoomControlResolver.FindGroupedLightId(groupId, groupType, groupedLights.Data);
    }

    private static UpdateLight BuildLightUpdate(HueAction action)
    {
        var update = new UpdateLight();
        return action.Operation switch
        {
            HueOperation.TurnOn => update.TurnOn(),
            HueOperation.TurnOff => update.TurnOff(),
            HueOperation.SetBrightness when action.BrightnessPercent is >= 1 and <= 100 => update.SetBrightness(
                action.BrightnessPercent.Value),
            HueOperation.SetColor when TryGetColor(action.Color, out var xy) => update.SetColor(xy.X, xy.Y),
            _ => throw new InvalidOperationException("The requested light change is invalid.")
        };
    }

    private static UpdateGroupedLight BuildGroupedUpdate(HueAction action)
    {
        var update = new UpdateGroupedLight();
        return action.Operation switch
        {
            HueOperation.TurnOn => update.TurnOn(),
            HueOperation.TurnOff => update.TurnOff(),
            HueOperation.SetBrightness when action.BrightnessPercent is >= 1 and <= 100 => update.SetBrightness(
                action.BrightnessPercent.Value),
            HueOperation.SetColor when TryGetColor(action.Color, out var xy) => update.SetColor(xy.X, xy.Y),
            _ => throw new InvalidOperationException("The requested room change is invalid.")
        };
    }

    private static bool TryGetColor(string? color, out (double X, double Y) xy)
    {
        xy = color?.Trim().ToLowerInvariant() switch
        {
            "red" => (.675, .322),
            "orange" => (.550, .410),
            "yellow" => (.443, .515),
            "green" => (.214, .709),
            "cyan" => (.170, .340),
            "blue" => (.150, .060),
            "purple" => (.382, .160),
            "pink" => (.458, .181),
            "white" => (.323, .329),
            "warm white" => (.458, .410),
            "cool white" => (.313, .323),
            _ => default
        };
        return xy != default;
    }
}