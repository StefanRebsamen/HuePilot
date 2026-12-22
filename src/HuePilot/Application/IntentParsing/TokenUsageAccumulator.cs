using OpenAI.Responses;

#pragma warning disable OPENAI001

namespace HuePilot.Application.IntentParsing;

/// <summary>Aggregates usage only when every completed provider response reports it.</summary>
internal sealed class TokenUsageAccumulator
{
    private long _input;
    private long _output;
    private long _total;
    private bool _hasResponse;
    private bool _missingUsage;

    public void Add(ResponseTokenUsage? usage)
    {
        _hasResponse = true;
        if (usage is null)
        {
            _missingUsage = true;
            return;
        }

        _input += usage.InputTokenCount;
        _output += usage.OutputTokenCount;
        _total += usage.TotalTokenCount;
    }

    public AiTokenUsage? Value => _hasResponse && !_missingUsage ? new(_input, _output, _total) : null;
}
