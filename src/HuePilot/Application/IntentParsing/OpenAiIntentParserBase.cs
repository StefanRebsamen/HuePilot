using HuePilot.Application.Chat;
using HuePilot.Application.Hue.Models;
using HuePilot.Application.Hue.Models.Intents;
using OpenAI.Responses;

#pragma warning disable OPENAI001

namespace HuePilot.Application.IntentParsing;

/// <summary>
/// Provides the common OpenAI client setup and conversation-history conversion used by Hue intent parsers.
/// </summary>
public abstract class OpenAiIntentParserBase : IIntentParser
{
    private const int MaxHistoryTurns = 12;
    private readonly IConfiguration _configuration;

    /// <summary>Initializes the parser with OpenAI configuration.</summary>
    protected OpenAiIntentParserBase(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    /// <inheritdoc />
    public abstract Task<IReadOnlyList<HueIntent>> ParseAsync(string request, IReadOnlyList<ChatTurn> history,
        IReadOnlyList<HueResource> availableResources, CancellationToken cancellationToken = default);

    /// <summary>Finds catalog groups containing the exact resource ID.</summary>
    protected static IEnumerable<HueResourceGroup> FindContainingGroups(IEnumerable<HueResourceGroup> groups,
        Guid resourceId)
    {
        return groups.Where(group => group.ContainsResource(resourceId));
    }

    /// <summary>Creates the configured OpenAI chat client.</summary>
    protected ResponsesClient CreateClient()
    {
        var apiKey = _configuration["OpenAI:ApiKey"] ?? _configuration["OPENAI_API_KEY"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException(
                "OpenAI is not configured. Set the OpenAI:ApiKey user secret to enable AI requests.");
        }

        return new ResponsesClient(apiKey);
    }

    /// <summary>The configured provider model.</summary>
    protected string Model => _configuration["OpenAI:Model"] ?? _configuration["OPENAI_MODEL"] ?? "gpt-6-luna";

    /// <summary>Builds the common system and recent conversation messages.</summary>
    protected static List<ResponseItem> CreateConversationMessages(string systemPrompt, IReadOnlyList<ChatTurn> history)
    {
        var messages = new List<ResponseItem> { ResponseItem.CreateSystemMessageItem(systemPrompt) };
        foreach (var turn in history.TakeLast(MaxHistoryTurns))
        {
            switch (turn.Role)
            {
                case "user":
                    messages.Add(ResponseItem.CreateUserMessageItem(turn.Content));
                    break;
                case "assistant":
                    messages.Add(ResponseItem.CreateAssistantMessageItem(turn.Content, null));
                    break;
            }
        }

        return messages;
    }
}