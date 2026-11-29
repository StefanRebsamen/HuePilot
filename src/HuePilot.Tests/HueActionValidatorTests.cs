using HuePilot.Application.Hue;
using HuePilot.Application.Hue.Models;
using HuePilot.Application.Hue.Models.Intents;
using HuePilot.Application.Hue.Validation;
using Microsoft.Extensions.Logging;

namespace HuePilot.Tests;

public sealed class HueActionValidatorTests
{
    private static readonly HueResource Office = new(Guid.NewGuid(), "Office", HueResourceType.Room);

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public void TryCreate_BrightnessIsOutsideAllowedRange_ReturnsValidationError(int brightness)
    {
        var intent = new SetBrightnessIntent(Office.Id, brightness);

        Assert.False(new HueActionValidator().TryCreate(intent, Office, out _, out var error));
        Assert.Contains("1 to 100", error);
    }

    [Fact]
    public void TryCreate_ColorIsUnsupported_ReturnsValidationError()
    {
        var intent = new SetColorIntent(Office.Id, "ultraviolet");

        Assert.False(new HueActionValidator().TryCreate(intent, Office, out _, out var error));
        Assert.Contains("named color", error);
    }

    [Fact]
    public void TryCreate_IntentTargetsAnotherResource_RejectsAction()
    {
        var intent = new TurnOnIntent(Guid.NewGuid());

        Assert.False(new HueActionValidator().TryCreate(intent, Office, out var action, out _));
        Assert.Null(action);
    }

    [Fact]
    public void TryCreate_InvalidBrightness_LogsSanitizedValidationRejection()
    {
        var logger = new ListLogger<HueActionValidator>();
        var validator = new HueActionValidator(logger);
        var intent = new SetBrightnessIntent(Office.Id, 101);

        Assert.False(validator.TryCreate(intent, Office, out _, out _));
        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Contains("BrightnessOutOfRange", entry.Message);
        Assert.DoesNotContain(Office.Name, entry.Message);
        Assert.DoesNotContain("101", entry.Message);
    }

    [Fact]
    public void TryCreate_FirstPipelineCriterionRejects_StopsBeforeLaterCriteriaAndActionCreation()
    {
        var first = new RecordingCriterion(new HueActionValidationFailure("First", "First error."));
        var second = new RecordingCriterion();
        var validator = new HueActionValidator([first, second]);

        var succeeded = validator.TryCreate(new TurnOnIntent(Office.Id), Office, out var action, out var error);

        Assert.False(succeeded);
        Assert.Null(action);
        Assert.Equal("First error.", error);
        Assert.Equal(1, first.InvocationCount);
        Assert.Equal(0, second.InvocationCount);
    }

    [Fact]
    public void TryCreate_BatchContainsAnInvalidLaterAction_ReturnsNoPartialActions()
    {
        TargetedHueIntent[] intents = [new TurnOnIntent(Office.Id), new SetBrightnessIntent(Office.Id, 101)];
        HueResource[] resources = [Office];

        var succeeded = new HueActionValidator().TryCreate(intents, resources, out var actions, out _);

        Assert.False(succeeded);
        Assert.Null(actions);
    }

    [Fact]
    public void TryCreate_EmptyBatch_ReturnsAnEmptyActionList()
    {
        var succeeded = new HueActionValidator().TryCreate([], [], out var actions, out var error);

        Assert.True(succeeded);
        Assert.Empty(actions!);
        Assert.Equal(string.Empty, error);
    }

    [Fact]
    public void TryCreate_ValidBatch_ReturnsEveryAction()
    {
        var light = new HueResource(Guid.NewGuid(), "Desk", HueResourceType.Light);
        TargetedHueIntent[] intents = [new TurnOnIntent(Office.Id), new TurnOffIntent(light.Id)];
        HueResource[] resources = [Office, light];

        var succeeded = new HueActionValidator().TryCreate(intents, resources, out var actions, out _);

        Assert.True(succeeded);
        Assert.Collection(actions!,
            action => Assert.Equal(HueOperation.TurnOn, action.Operation),
            action => Assert.Equal(HueOperation.TurnOff, action.Operation));
    }

    [Fact]
    public void TryCreate_BatchTargetAppearsTwiceInCatalog_RejectsEveryAction()
    {
        TargetedHueIntent[] intents = [new TurnOnIntent(Office.Id)];
        HueResource[] resources = [Office, Office with { Name = "Duplicate" }];

        var succeeded = new HueActionValidator().TryCreate(intents, resources, out var actions, out _);

        Assert.False(succeeded);
        Assert.Null(actions);
    }

    private sealed class RecordingCriterion(HueActionValidationFailure? failure = null) : IHueActionCriterion
    {
        public int InvocationCount { get; private set; }

        public HueActionValidationFailure? Validate(HueActionValidationContext context)
        {
            InvocationCount++;
            return failure;
        }
    }
}
