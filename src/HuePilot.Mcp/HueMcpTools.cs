using System.ComponentModel;
using System.Net.Sockets;
using System.Text.Json;
using HuePilot.Application.Hue;
using HuePilot.Application.Hue.Models;
using HuePilot.Application.Hue.Models.Intents;
using HuePilot.Application.Hue.Validation;
using ModelContextProtocol.Server;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace HuePilot.Mcp;

/// <summary>
/// Exposes a narrow set of Hue discovery and control tools to MCP clients. Every mutation is resolved against
/// current Bridge resources and reuses HuePilot's application validator.
/// </summary>
[McpServerToolType]
public static class HueMcpTools
{
    /// <summary>
    /// Returns currently discovered rooms, zones, lights, scenes, and their group associations without changing
    /// device state.
    /// </summary>
    /// <param name="type">Optional resource type filter: all, room, zone, light, or scene.</param>
    /// <param name="hueService">The application Hue service, supplied by dependency injection.</param>
    /// <param name="cancellationToken">Cancels the Bridge lookup if the MCP client cancels the request.</param>
    /// <returns>JSON describing each matching resource and its room/zone associations.</returns>
    [McpServerTool(Name = "list_hue_resources", Title = "List Hue rooms, zones, lights, and scenes")]
    [Description(
        "Read-only. List Hue resources and their IDs. Use a returned resource ID with the control tools; never guess an ID.")]
    public static async Task<string> ListHueResources(
        [Description("Filter by resource type: all, room, zone, light, or scene.")] string type = "all",
        IHueService? hueService = null, CancellationToken cancellationToken = default)
    {
        if (hueService is null)
        {
            throw new InvalidOperationException("Hue service is unavailable.");
        }

        if (type != "all" && (!HueResourceTypeExtensions.TryParseHueV2WireType(type, out var resourceType) ||
                              resourceType is HueResourceType.Device or HueResourceType.GroupedLight))
        {
            return "Not applied: type must be all, room, zone, light, or scene.";
        }

        try
        {
            var resources = await hueService.GetResourcesAsync(cancellationToken);
            var groups = resources.OfType<HueResourceGroup>().ToArray();
            var selected = resources
                .Where(resource =>
                    type == "all" || resource.Type.ToHueV2WireType().Equals(type, StringComparison.OrdinalIgnoreCase))
                .OrderBy(resource => resource.Type).ThenBy(resource => resource.Name, StringComparer.OrdinalIgnoreCase)
                .Select(resource => new
                {
                    resource.Id,
                    resource.Name,
                    resource.Type,
                    groups = groups.Where(group => group.ContainsResource(resource.Id))
                        .Select(group => new { group.Id, group.Name, group.Type })
                });
            return JsonSerializer.Serialize(selected, new JsonSerializerOptions { WriteIndented = true });
        }
        catch (HttpRequestException ex)
        {
            return BridgeUnavailable(ex);
        }
    }

    /// <summary>Gets the current power, brightness, and available xy color state for one Hue resource.</summary>
    [McpServerTool(Name = "get_hue_status", Title = "Get current Hue light status")]
    [Description(
        "Read-only. Gets the current on/off state, brightness, and xy color coordinates for a discovered light, room, or zone.")]
    public static async Task<string> GetHueStatus(
        [Description("Exact ID of a discovered light, room, or zone from list_hue_resources.")] string resourceId,
        IHueService? hueService = null, CancellationToken cancellationToken = default)
    {
        if (hueService is null)
        {
            return "Hue service is unavailable.";
        }

        try
        {
            if (!TryParseResourceId(resourceId, out var id))
            {
                return "That ID is not a currently discovered Hue resource. Use a UUID from list_hue_resources.";
            }

            var matches = FindResourcesById(await hueService.GetResourcesAsync(cancellationToken), id);
            if (matches.Length == 0)
            {
                return "That ID is not a currently discovered Hue resource. List resources and try again.";
            }

            if (matches is not [var target])
            {
                return "That resource ID was not unique. List resources and try again.";
            }

            if (target.Type is not (HueResourceType.Light or HueResourceType.Room or HueResourceType.Zone))
            {
                return $"Hue status cannot be reported for a {target.Type}.";
            }

            return JsonSerializer.Serialize(await hueService.GetStatusAsync(target, cancellationToken),
                new JsonSerializerOptions { WriteIndented = true });
        }
        catch (HttpRequestException ex)
        {
            return BridgeUnavailable(ex);
        }
    }

    /// <summary>Turns one currently discovered light, room, or zone on or off.</summary>
    /// <param name="resourceId">Exact ID returned by <see cref="ListHueResources" />.</param>
    /// <param name="on"><see langword="true" /> to turn on; <see langword="false" /> to turn off.</param>
    /// <param name="hueService">The application Hue service, supplied by dependency injection.</param>
    /// <param name="logger">The sanitized MCP operation logger, supplied by dependency injection.</param>
    /// <param name="cancellationToken">Cancels the Bridge operation if the MCP client cancels the request.</param>
    /// <returns>A confirmation or a safe explanation that the action was not applied.</returns>
    [McpServerTool(Name = "set_hue_power", Title = "Turn a Hue light or room on or off")]
    [Description(
        "Changes power for one discovered Hue light, room, or zone. This controls real devices. Call list_hue_resources first and use its exact ID.")]
    public static Task<string> SetHuePower(
        [Description("Exact ID of a discovered light, room, or zone from list_hue_resources.")] string resourceId,
        [Description("True to turn on; false to turn off.")] bool on, IHueService? hueService = null,
        ILogger? logger = null, CancellationToken cancellationToken = default)
    {
        return ApplyAsync(resourceId, on ? HueOperation.TurnOn : HueOperation.TurnOff, null, null, null,
            [HueResourceType.Light, HueResourceType.Room, HueResourceType.Zone], hueService, logger, cancellationToken);
    }

    /// <summary>Sets brightness on one currently discovered light or room.</summary>
    /// <param name="resourceId">Exact ID returned by <see cref="ListHueResources" />.</param>
    /// <param name="brightnessPercent">Whole-number brightness from 1 through 100.</param>
    /// <param name="hueService">The application Hue service, supplied by dependency injection.</param>
    /// <param name="logger">The sanitized MCP operation logger, supplied by dependency injection.</param>
    /// <param name="cancellationToken">Cancels the Bridge operation if the MCP client cancels the request.</param>
    /// <returns>A confirmation or a safe explanation that the action was not applied.</returns>
    [McpServerTool(Name = "set_hue_brightness", Title = "Set Hue brightness")]
    [Description(
        "Sets brightness on one discovered Hue light or room to a whole-number percentage from 1 to 100. This controls real devices. Use an exact ID from list_hue_resources.")]
    public static Task<string> SetHueBrightness(
        [Description("Exact ID of a discovered light or room from list_hue_resources.")] string resourceId,
        [Description("Brightness percentage, from 1 to 100 inclusive.")] int brightnessPercent,
        IHueService? hueService = null, ILogger? logger = null, CancellationToken cancellationToken = default)
    {
        return ApplyAsync(resourceId, HueOperation.SetBrightness, brightnessPercent, null, null,
            [HueResourceType.Light, HueResourceType.Room, HueResourceType.Zone], hueService, logger, cancellationToken);
    }

    /// <summary>Sets a supported named color on one currently discovered light or room.</summary>
    /// <param name="resourceId">Exact ID returned by <see cref="ListHueResources" />.</param>
    /// <param name="color">An allowlisted color name accepted by the application validator.</param>
    /// <param name="hueService">The application Hue service, supplied by dependency injection.</param>
    /// <param name="logger">The sanitized MCP operation logger, supplied by dependency injection.</param>
    /// <param name="cancellationToken">Cancels the Bridge operation if the MCP client cancels the request.</param>
    /// <returns>A confirmation or a safe explanation that the action was not applied.</returns>
    [McpServerTool(Name = "set_hue_color", Title = "Set Hue color")]
    [Description(
        "Sets a discovered Hue light or room to a supported named color: red, orange, yellow, green, cyan, blue, purple, pink, white, warm white, or cool white. This controls real devices. Use an exact ID from list_hue_resources.")]
    public static Task<string> SetHueColor(
        [Description("Exact ID of a discovered light or room from list_hue_resources.")] string resourceId,
        [Description(
            "Supported named color: red, orange, yellow, green, cyan, blue, purple, pink, white, warm white, or cool white.")]
        string color, IHueService? hueService = null, ILogger? logger = null,
        CancellationToken cancellationToken = default)
    {
        return ApplyAsync(resourceId, HueOperation.SetColor, null, color, null,
            [HueResourceType.Light, HueResourceType.Room, HueResourceType.Zone], hueService, logger, cancellationToken);
    }

    /// <summary>Activates a discovered scene on the room or zone associated with that scene.</summary>
    /// <param name="sceneId">Exact scene ID returned by <see cref="ListHueResources" />.</param>
    /// <param name="roomId">Optional room ID used to verify the scene's room association.</param>
    /// <param name="hueService">The application Hue service, supplied by dependency injection.</param>
    /// <param name="logger">The sanitized MCP operation logger, supplied by dependency injection.</param>
    /// <param name="cancellationToken">Cancels the Bridge operation if the MCP client cancels the request.</param>
    /// <returns>A confirmation or a safe explanation that the action was not applied.</returns>
    [McpServerTool(Name = "activate_hue_scene", Title = "Activate an existing Hue scene")]
    [Description(
        "Activates one existing Hue scene on its associated room or zone. This controls real devices. Call list_hue_resources with type scene and use the exact ID. Optionally provide roomId to verify the scene is associated with that room.")]
    public static Task<string> ActivateHueScene(
        [Description("Exact ID of an existing scene from list_hue_resources.")] string sceneId,
        [Description(
            "Optional exact room ID from list_hue_resources. If supplied, the scene must be associated with this room.")]
        string? roomId = null, IHueService? hueService = null, ILogger? logger = null,
        CancellationToken cancellationToken = default)
    {
        return ApplyAsync(sceneId, HueOperation.ActivateScene, null, null, roomId, [HueResourceType.Scene], hueService,
            logger, cancellationToken);
    }

    private static async Task<string> ApplyAsync(string resourceId, HueOperation operation, int? brightnessPercent,
        string? color, string? requiredRoomId, HueResourceType[] allowedTypes, IHueService? hueService,
        ILogger? logger, CancellationToken cancellationToken)
    {
        var operationLogger = logger ?? NullLogger.Instance;
        operationLogger.LogInformation("MCP Hue mutation started {Operation}", operation);
        if (hueService is null)
        {
            return "Not applied: Hue service is unavailable.";
        }

        try
        {
            if (!TryParseResourceId(resourceId, out var id))
            {
                return
                    "Not applied: that ID is not a currently discovered Hue resource. Use a UUID from list_hue_resources.";
            }

            // Refresh before every mutation so stale IDs or resources removed from the Bridge are rejected.
            var resources = await hueService.GetResourcesAsync(cancellationToken);
            var matches = FindResourcesById(resources, id);
            if (matches.Length == 0)
            {
                return "Not applied: that ID is not a currently discovered Hue resource. List resources and try again.";
            }

            if (matches.Length != 1)
            {
                return "Not applied: the resource ID was not unique.";
            }

            var target = matches[0];
            if (!allowedTypes.Contains(target.Type))
            {
                return $"Not applied: {operation} cannot be used on a {target.Type.ToHueV2WireType()}.";
            }

            Guid? groupId = null;
            if (requiredRoomId is not null)
            {
                if (!TryParseResourceId(requiredRoomId, out var roomId) ||
                    FindResourcesById(resources, roomId) is not [HueResourceGroup group] ||
                    !group.ContainsResource(target.Id))
                {
                    return
                        "Not applied: that scene is not associated with the requested room or zone. List resources to see its group associations.";
                }

                groupId = roomId;
            }

            // Keep MCP writes on the same validation path as chat and tool-calling proposals.
            TargetedHueIntent intent = operation switch
            {
                HueOperation.TurnOn => new TurnOnIntent(target.Id),
                HueOperation.TurnOff => new TurnOffIntent(target.Id),
                HueOperation.SetBrightness => new SetBrightnessIntent(target.Id, brightnessPercent),
                HueOperation.SetColor => new SetColorIntent(target.Id, color),
                HueOperation.ActivateScene => new ActivateSceneIntent(target.Id, groupId),
                _ => throw new InvalidOperationException("That Hue operation is not allowed.")
            };
            if (!new HueActionValidator().TryCreate(intent, target, out var action, out var validationError))
            {
                operationLogger.LogWarning("MCP Hue mutation rejected {Operation} for {ResourceType} {ResourceId}",
                    operation, target.Type, target.Id);
                return $"Not applied: {validationError}";
            }

            await hueService.ExecuteAsync(action!, cancellationToken);
            operationLogger.LogInformation("MCP Hue mutation completed {Operation} for {ResourceType} {ResourceId}",
                operation, target.Type, target.Id);
            return $"Applied {operation} to {target.Type} ‘{target.Name}’.";
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (HttpRequestException ex)
        {
            operationLogger.LogWarning(ex, "MCP Hue mutation Bridge request failed {Operation}", operation);
            return BridgeUnavailable(ex);
        }
        catch
        {
            operationLogger.LogError("MCP Hue mutation failed {Operation}", operation);
            return
                "The Hue Bridge could not complete the action. Check Bridge connectivity and the resource's capabilities.";
        }
    }

    private static bool TryParseResourceId(string? value, out Guid id)
    {
        return Guid.TryParseExact(value, "D", out id) && value?.Length == 36 && id != Guid.Empty;
    }

    private static HueResource[] FindResourcesById(IReadOnlyList<HueResource> resources, Guid id)
    {
        return resources.Where(resource => resource.Id == id).Take(2).ToArray();
    }

    private static string BridgeUnavailable(HttpRequestException exception)
    {
        var socketError = exception.InnerException as SocketException;
        return socketError is null
            ? "Could not reach the Hue Bridge. Verify its IP address, application key, and local-network connection."
            : $"Could not reach the Hue Bridge (network error: {socketError.SocketErrorCode}). Verify the Bridge IP and that this MCP server is on the same reachable local network.";
    }
}
