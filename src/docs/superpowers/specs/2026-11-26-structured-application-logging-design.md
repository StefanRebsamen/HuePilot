# Structured application logging — design

## Intent

Make it possible to follow a Hue request safely from intent-parser invocation through resource grounding, validation, confirmation planning, and Bridge execution. The logs are for operators diagnosing why a request was clarified, rejected, or failed; they are not conversation storage.

## Goals

- Emit structured `ILogger<T>` events at parser, resolver, validator, conversation-service, Hue-service, and MCP operation boundaries.
- Include operation, intent kind, resource type, opaque resource/group IDs, counts, selected AI approach, and sanitized outcome/reason fields.
- Record parser start/completion/failure/cancellation without provider prompts, provider responses, conversation history, or resource names.
- Preserve the current safety and execution behavior, including independent validation before execution.

## Non-goals

- No changes to the existing optional technical conversation diagnostics or its configuration.
- No persistence, telemetry provider, authentication, remote logging, or logging of secrets, raw user text, model payloads, resource names, Bridge IP addresses, or Bridge credentials.

## Approaches

1. **Dependency-injected structured logging (selected).** Convert the static validator to an injected application service and give each relevant component a typed logger. This keeps all event emission testable, follows ASP.NET Core conventions, and lets configuration control output.
2. **Static/global logger calls.** Rejected because it bypasses dependency injection and makes validation logging harder to test and configure.
3. **Log only at the UI boundary.** Rejected because it cannot distinguish parser, grounding, validation, and Bridge failures.

## Design

- Register `HueActionValidator` with the application service collection; inject it wherever validation currently uses its static method.
- `DynamicIntentParser`, both OpenAI parsers, and `HueIntentResolver` log parser selection, invocation, completion/cancellation/failure, and sanitized resolution outcomes. Parser events use intent counts/types and call counts, not request or response text.
- `HueActionValidator` logs an accepted/rejected operation with resource ID/type and a stable rejection category; it does not log values such as a requested color or brightness.
- `HueConversationService` logs catalog count, plan outcome, confirmation requirement, and execution start/completion/failure. `HueApiHueService` logs Bridge operation lifecycle without connection data. MCP tools log tool operation outcomes using the same safe fields.
- Use `Information` for normal lifecycle outcomes, `Warning` for user-correctable clarification or validation rejection, and `Error` for unexpected provider/Bridge failures. Cancellation remains a non-error event.

## Verification

- Focused tests capture logger entries through a test logger provider and prove that parser, resolver/validator, and conversation paths emit expected event IDs/categories without request text or resource names.
- Existing parser, validation, conversation, MCP, and Hue adapter tests continue to pass without a physical Bridge or live AI service.
- Run the full solution test suite and build.
