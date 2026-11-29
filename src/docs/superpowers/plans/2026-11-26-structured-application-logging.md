# Structured Application Logging Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Emit safe, structured logs that trace a Hue request through parser selection, resolution, validation, planning, and Hue/MCP execution.

**Architecture:** Use constructor-injected typed `ILogger<T>` instances at application boundaries. Convert `HueActionValidator` from a static utility to a DI-registered service so validation is logged through the same configurable pipeline. Logs contain only identifiers, enum-like operation/outcome fields, and counts; raw chat/model data, names, values, and secrets never enter operational logs.

**Tech Stack:** .NET 10, ASP.NET Core dependency injection and `Microsoft.Extensions.Logging`, xUnit.

**Spec:** `docs/superpowers/specs/2026-11-26-structured-application-logging-design.md`

## Global Constraints

- Never log credentials, Bridge connection details, raw user requests, chat history, model prompts/responses, resource names, or complete resource catalogs.
- Preserve ID-first resource grounding, independent validation before action execution, and all existing user-visible behavior.
- Tests must not require a Hue Bridge or a live AI provider.
- Do not alter the existing optional raw technical conversation diagnostics feature.

## Review Focus

- A parser start/completion event records parser strategy and counts, but not the raw request or provider response; test in Task 2.
- A validation rejection includes the safe operation/resource metadata and rejection category, but omits brightness/color values and names; test in Task 1.
- A resolver clarification has a traceable safe outcome without its user-facing question or target name; test in Task 2.
- Planning/execution cancellation logs as informational and is never converted into an error or a successful action; test in Task 3.
- Bridge/MCP failure logging reports a stable operation/outcome category without Bridge endpoint/key data; test in Task 4.

### Task 1: Injectable validation logging

**Files:**
- Modify: `HuePilot/Application/Hue/HueActionValidator.cs`
- Modify: `HuePilot/Application/Hue/HueConversationService.cs`
- Modify: `HuePilot.Mcp/HueMcpTools.cs`
- Modify: `HuePilot/Application/HuePilotServiceCollectionExtensions.cs`
- Modify: `HuePilot.Tests/HueActionValidatorTests.cs`
- Create: `HuePilot.Tests/TestLogging.cs`

**Interfaces:**
- Consumes: `ILogger<HueActionValidator>`.
- Produces: injectable `HueActionValidator.TryCreate(TargetedHueIntent intent, HueResource target, out HueAction? action, out string error)` and registered service.

- [ ] Write a failing validator test using the in-memory test logger which rejects an invalid brightness and asserts a warning event has only operation, resource ID/type, and rejection category metadata.
- [ ] Run `dotnet test HuePilot.Tests --filter FullyQualifiedName~HueActionValidatorTests` and confirm the test fails because `HueActionValidator` cannot yet accept a logger.
- [ ] Create `TestLogging.cs` with a provider/logger that captures level, event ID, message template, and structured state without writing output.
- [ ] Convert `HueActionValidator` to a DI service, add structured success/rejection events without target names or requested values, inject it into current conversation/MCP consumers, and register it in `AddHuePilotServices`.
- [ ] Run the focused validator tests and confirm they pass.

### Task 2: Intent parser and resolver logging

**Files:**
- Modify: `HuePilot/Application/IntentParsing/DynamicIntentParser.cs`
- Modify: `HuePilot/Application/IntentParsing/OpenAiToolCallingIntentParser.cs`
- Modify: `HuePilot/Application/IntentParsing/OpenAiStructuredIntentParser.cs`
- Modify: `HuePilot/Application/IntentParsing/HueIntentResolver.cs`
- Modify: `HuePilot.Tests/OpenAiToolCallingIntentParserTests.cs`
- Modify: `HuePilot.Tests/OpenAiStructuredIntentParserTests.cs`

**Interfaces:**
- Consumes: `ILogger<T>` injected into parser/resolver constructors.
- Produces: parser selection/start/completion/cancellation/failure and resolver accepted/clarification structured events.

- [ ] Write failing parser/resolver tests that capture a structured parser completion and a resolver clarification, asserting neither log state nor rendered message contains test request text or resource names.
- [ ] Run the focused parser tests and confirm they fail because the components do not expose injectable logger paths/events.
- [ ] Inject typed loggers; log selected approach, parser lifecycle, model/tool call counts, intent count/type summaries, and resolver outcome/rejection category. Preserve raw diagnostics exactly as-is and do not add their content to `ILogger` events.
- [ ] Run the focused parser tests and confirm they pass.

### Task 3: Conversation and Hue adapter lifecycle logging

**Files:**
- Modify: `HuePilot/Application/Hue/HueConversationService.cs`
- Modify: `HuePilot/Application/Hue/HueApiHueService.cs`
- Modify: `HuePilot.Tests/HueConversationServiceTests.cs`
- Modify: `HuePilot.Tests/HueApiHueServiceTests.cs`

**Interfaces:**
- Consumes: typed loggers and the injectable validator from Task 1.
- Produces: sanitized planning and Bridge execution lifecycle events.

- [ ] Write failing tests for a conversation clarification and a cancelled/failing Hue operation that capture their respective warning/information/error categories without request text, resource names, Bridge IP, or key.
- [ ] Run the focused conversation and Hue adapter tests and confirm they fail because expected lifecycle events are absent.
- [ ] Inject typed loggers into the service classes and add resource-count, plan-outcome, confirmation, execution-start/completion/cancellation/failure events using only permitted metadata. Re-throw cancellations and preserve existing exceptions/results.
- [ ] Run the focused tests and confirm they pass.

### Task 4: MCP tool operation logging

**Files:**
- Modify: `HuePilot.Mcp/HueMcpTools.cs`
- Modify: `HuePilot.Mcp/Program.cs` if its service registration needs logger/validator resolution changes
- Modify: existing MCP tests, or create `HuePilot.Tests/HueMcpToolsTests.cs` if no covered test file exists

**Interfaces:**
- Consumes: application `HueActionValidator` and `ILogger` supplied by the MCP host/tool invocation.
- Produces: safe MCP discovery/status/mutation outcome logs.

- [ ] Identify the MCP host's testable dependency-injection path and write a failing tool test that causes a rejected mutation; assert its warning event identifies the operation/outcome but not input value/resource name.
- [ ] Run the focused MCP test and confirm it fails because no matching event exists.
- [ ] Add structured MCP operation start/outcome/failure logs, keeping tool response text and Hue behavior unchanged.
- [ ] Run the focused MCP test and confirm it passes.

### Task 5: Full verification

**Files:**
- Modify: any tests required by constructor/API migration from Tasks 1–4.

**Interfaces:**
- Consumes: the completed logging-enabled application.
- Produces: verified solution build and test suite.

- [ ] Run `dotnet test HuePilot.sln` and resolve any regression caused by the logging/DI migration.
- [ ] Run `dotnet build HuePilot.sln` and confirm zero build errors.
- [ ] Inspect `git diff --check` and `git diff` to verify no secret, raw request/provider content, resource names, or unrelated user changes were added.
