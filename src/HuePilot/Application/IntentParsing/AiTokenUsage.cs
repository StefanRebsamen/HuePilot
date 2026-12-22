namespace HuePilot.Application.IntentParsing;

/// <summary>Provider-reported token counts summed across a single request.</summary>
public sealed record AiTokenUsage(long Input, long Output, long Total);
