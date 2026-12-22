using HuePilot.Application.Chat;
using HuePilot.Application.Hue.Models;
using HuePilot.Application.Hue.Models.Intents;
using Microsoft.Extensions.Logging.Abstractions;

namespace HuePilot.Application.IntentParsing;

/// <summary>
/// Selects the parsing strategy configured for the current circuit and exposes that strategy's diagnostics.
/// A parser is created for each request so counters and conversation logs cannot leak between requests.
/// </summary>
public sealed class DynamicIntentParser : IIntentParser, IAiCallDiagnostics
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<DynamicIntentParser> _logger;
    private readonly ILoggerFactory _loggerFactory;
    private readonly AiApproachState _state;
    private IIntentParser? _active;

    /// <summary>Creates the dynamic parser.</summary>
    public DynamicIntentParser(AiApproachState state, IConfiguration configuration,
        ILogger<DynamicIntentParser>? logger = null, ILoggerFactory? loggerFactory = null)
    {
        _state = state;
        _configuration = configuration;
        _logger = logger ?? NullLogger<DynamicIntentParser>.Instance;
        _loggerFactory = loggerFactory ?? NullLoggerFactory.Instance;
    }

    /// <inheritdoc />
    public int LastModelCallCount => (_active as IAiCallDiagnostics)?.LastModelCallCount ?? 0;

    /// <inheritdoc />
    public int LastToolCallCount => (_active as IAiCallDiagnostics)?.LastToolCallCount ?? 0;

    /// <inheritdoc />
    public AiTokenUsage? LastTokenUsage => (_active as IAiCallDiagnostics)?.LastTokenUsage;

    /// <inheritdoc />
    public string LastConversationLog => (_active as IAiCallDiagnostics)?.LastConversationLog ?? "";

    /// <summary>Parses a request with the parser selected for the current circuit.</summary>
    public async Task<IReadOnlyList<HueIntent>> ParseAsync(string request, IReadOnlyList<ChatTurn> history,
        IReadOnlyList<HueResource> availableResources, CancellationToken cancellationToken = default)
    {
        // The selected approach controls how the model is constrained; both implementations still return
        // untrusted intents that the application layer must validate before executing Hue operations.
        _logger.LogInformation("Intent parser selected {Approach}", _state.Current);
        _active = _state.Current switch
        {
            AiApproach.Tools => new OpenAiToolCallingIntentParser(_configuration,
                _loggerFactory.CreateLogger<OpenAiToolCallingIntentParser>(), _loggerFactory),
            AiApproach.Structured => new OpenAiStructuredIntentParser(_configuration,
                _loggerFactory.CreateLogger<OpenAiStructuredIntentParser>(), _loggerFactory),
            _ => throw new NotSupportedException()
        };

        return await _active.ParseAsync(request, history, availableResources, cancellationToken);
    }
}
