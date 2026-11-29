# Hue Action Validator Pipeline Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace the monolithic Hue action validator with injectable single-action and atomic-batch validation pipelines.

**Architecture:** `HueActionValidator` remains the application-facing façade and preserves its single-action API. It creates an action-validation context, runs ordered `IHueActionCriterion` implementations, then runs `IHueActionBatchCriterion` implementations for batch requests; a failure returns no actions. Criteria own deterministic safety checks while the façade retains sanitized logging and action construction.

**Tech Stack:** .NET 10, C#, Microsoft dependency injection/logging, xUnit.

**Spec:** `src/docs/superpowers/specs/2026-11-29-hue-action-validator-pipeline-design.md`

## Global Constraints

- Hue Bridge credentials and AI keys remain server-only and must not be committed.
- AI output is untrusted; IDs must be validated against discovered Hue resources before execution.
- Allowed operations remain on/off, brightness, color, and activation of existing scenes.
- A batch is atomic: any per-action or batch failure returns no executable actions.
- Tests must use fakes and require neither a physical Hue Bridge nor a live AI service.

## Review Focus

- An empty batch succeeds with an empty action list; test it in Task 3.
- A missing or duplicate resource ID in the catalog rejects the entire batch; test it in Task 3.
- A valid first action followed by an invalid action never exposes the first action; test it in Task 3.
- Conflicting operations targeting one resource reject the whole batch; test it in Task 2.
- Existing single-action callers preserve validation messages and sanitized log categories; test it in Task 3.

---

### Task 1: Introduce validation pipeline contracts and per-action criteria

**Files:**
- Create: `src/HuePilot/Application/Hue/Validation/HueActionValidationContext.cs`
- Create: `src/HuePilot/Application/Hue/Validation/HueActionValidationFailure.cs`
- Create: `src/HuePilot/Application/Hue/Validation/IHueActionCriterion.cs`
- Create: `src/HuePilot/Application/Hue/Validation/Criteria/*.cs`
- Modify: `src/HuePilot/Application/Hue/HueActionValidator.cs`
- Test: `src/HuePilot.Tests/HueActionValidatorTests.cs`

**Interfaces:**
- Produces `IHueActionCriterion.Validate(HueActionValidationContext context): HueActionValidationFailure?`.
- Produces a context containing `TargetedHueIntent Intent` and resolved `HueResource Target`.
- `HueActionValidator` consumes an ordered `IEnumerable<IHueActionCriterion>` and preserves `TryCreate(TargetedHueIntent, HueResource, out HueAction?, out string)`.

- [ ] **Step 1: Write failing single-action pipeline tests**

Add tests proving injected criteria run in registration order and that the first failure supplies the user-safe error while preventing action creation.

- [ ] **Step 2: Run the focused test to verify it fails**

Run: `dotnet test src/HuePilot.Tests/HuePilot.Tests.csproj --filter FullyQualifiedName~HueActionValidatorTests`
Expected: FAIL because the criterion contract/constructor injection does not exist.

- [ ] **Step 3: Implement contracts, existing safety criteria, and façade orchestration**

Move target, brightness, color, resource-type, and scene compatibility checks into criteria returning the existing category/message pairs. Make `HueActionValidator` execute criteria in order, retain centralized sanitized logging, and build the allowed `HueAction` only after success.

- [ ] **Step 4: Run focused validator tests**

Run: `dotnet test src/HuePilot.Tests/HuePilot.Tests.csproj --filter FullyQualifiedName~HueActionValidatorTests`
Expected: PASS.

### Task 2: Add atomic batch criteria and a batch validator API

**Files:**
- Create: `src/HuePilot/Application/Hue/Validation/HueActionBatchValidationContext.cs`
- Create: `src/HuePilot/Application/Hue/Validation/IHueActionBatchCriterion.cs`
- Create: `src/HuePilot/Application/Hue/Validation/Criteria/ConflictingTargetOperationCriterion.cs`
- Modify: `src/HuePilot/Application/Hue/HueActionValidator.cs`
- Test: `src/HuePilot.Tests/HueActionValidatorTests.cs`

**Interfaces:**
- Produces `IHueActionBatchCriterion.Validate(HueActionBatchValidationContext context): HueActionValidationFailure?`.
- Produces `HueActionValidator.TryCreate(IReadOnlyList<TargetedHueIntent> intents, IReadOnlyList<HueResource> resources, out IReadOnlyList<HueAction>? actions, out string error)`.
- Consumes successful per-action results before any batch criterion executes.

- [ ] **Step 1: Write failing batch-criterion tests**

Add a test where two otherwise valid intents resolve to one resource with conflicting operations and assert the batch fails with no actions.

- [ ] **Step 2: Run the focused test to verify it fails**

Run: `dotnet test src/HuePilot.Tests/HuePilot.Tests.csproj --filter FullyQualifiedName~HueActionValidatorTests`
Expected: FAIL because no atomic batch API or batch criterion exists.

- [ ] **Step 3: Implement batch context, contract, conflict criterion, and atomic orchestration**

Resolve each intent against exactly one catalog resource, run the complete single-action pipeline for all items, then run batch criteria. Return `null` actions on every failure; return an empty list for an empty batch.

- [ ] **Step 4: Run focused validator tests**

Run: `dotnet test src/HuePilot.Tests/HuePilot.Tests.csproj --filter FullyQualifiedName~HueActionValidatorTests`
Expected: PASS.

### Task 3: Register the pipelines and cover compatibility/safety cases

**Files:**
- Modify: `src/HuePilot/Application/HuePilotServiceCollectionExtensions.cs`
- Modify: `src/HuePilot.Tests/HuePilotServiceCollectionExtensionsTests.cs`
- Modify: `src/HuePilot.Tests/HueActionValidatorTests.cs`

**Interfaces:**
- Consumes `IHueActionCriterion` and `IHueActionBatchCriterion` registrations in execution order.
- Produces a DI-resolved `HueActionValidator` ready for application callers.

- [ ] **Step 1: Write failing DI and atomic-batch tests**

Cover the default criterion registrations/order, valid batch success, empty batch success, unknown and duplicate catalog target failures, an invalid later action returning no actions, and unchanged single-action rejection/logging behavior.

- [ ] **Step 2: Run the focused test set to verify it fails**

Run: `dotnet test src/HuePilot.Tests/HuePilot.Tests.csproj --filter "FullyQualifiedName~HueActionValidatorTests|FullyQualifiedName~HuePilotServiceCollectionExtensionsTests"`
Expected: FAIL until all default registrations and batch cases are implemented.

- [ ] **Step 3: Register default criteria in explicit safety order**

Register all per-action and batch criteria as scoped services before resolving `HueActionValidator`, with no direct dependency on bridge or provider implementations.

- [ ] **Step 4: Run the focused test set**

Run: `dotnet test src/HuePilot.Tests/HuePilot.Tests.csproj --filter "FullyQualifiedName~HueActionValidatorTests|FullyQualifiedName~HuePilotServiceCollectionExtensionsTests"`
Expected: PASS.

### Task 4: Update design, architecture decision, and user documentation

**Files:**
- Modify: `src/docs/superpowers/specs/2026-11-29-hue-action-validator-pipeline-design.md`
- Modify: `docs/decisions/0001-initial-architecture.md`
- Modify: `README.md`

**Interfaces:**
- Documents the pipeline boundary and atomic batch guarantee implemented by Tasks 1–3.

- [ ] **Step 1: Update the validator-pipeline design**

Describe the concrete per-action and batch criterion contracts, their execution order, catalog resolution, and all-or-nothing result semantics.

- [ ] **Step 2: Update the ADR**

Record that HuePilot’s application-owned mutation boundary uses extensible deterministic validation pipelines for individual and compound proposed operations.

- [ ] **Step 3: Update the README architecture narrative**

Explain that multi-action requests are fully validated—including cross-action checks—before any sequential execution begins, and are rejected as a whole on failure.

- [ ] **Step 4: Verify documentation references and repository build**

Run: `dotnet build src/HuePilot.sln`
Expected: PASS with no warnings introduced by this change.

### Task 5: Full verification

**Files:**
- Test: `src/HuePilot.sln`

- [ ] **Step 1: Run the full offline suite**

Run: `dotnet test src/HuePilot.sln`
Expected: PASS; no test requires a Hue Bridge or AI service.

- [ ] **Step 2: Review the final diff**

Run: `git diff --check` and `git diff -- src/HuePilot/Application/Hue src/HuePilot.Tests docs README.md`
Expected: no whitespace errors; changes restricted to the validation pipeline, registrations, tests, and requested documentation.
