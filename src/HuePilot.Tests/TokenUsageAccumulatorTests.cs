using HuePilot.Application.IntentParsing;
using OpenAI.Responses;

#pragma warning disable OPENAI001

namespace HuePilot.Tests;

public sealed class TokenUsageAccumulatorTests
{
    [Fact]
    public void Value_SumsEveryProviderResponse()
    {
        var accumulator = new TokenUsageAccumulator();
        accumulator.Add(new ResponseTokenUsage { InputTokenCount = 100, OutputTokenCount = 20, TotalTokenCount = 120 });
        accumulator.Add(new ResponseTokenUsage { InputTokenCount = 140, OutputTokenCount = 30, TotalTokenCount = 170 });

        Assert.Equal(new AiTokenUsage(240, 50, 290), accumulator.Value);
    }

    [Fact]
    public void Value_IsUnavailableWhenAnyResponseOmitsUsage()
    {
        var accumulator = new TokenUsageAccumulator();
        Assert.Null(accumulator.Value);
        accumulator.Add(new ResponseTokenUsage { InputTokenCount = 10, OutputTokenCount = 5, TotalTokenCount = 15 });
        accumulator.Add(null);
        Assert.Null(accumulator.Value);
    }
}
