# Hue action validator pipeline — design

## Intent

Make Hue action validation easier to read and extend by expressing its criteria as an ordered pipeline, while allowing one compound request to be validated atomically.

## Goals

- Preserve the existing single-intent `TryCreate` API and its validation behavior.
- Express target matching, value constraints, supported resource types, operation/resource compatibility, and action creation as small named validation steps.
- Add a list-based validation API that either returns actions for every input intent or returns no actions and one user-safe validation error.
- Keep all validation deterministic, catalog-grounded through the supplied resources, and independently usable at execution boundaries.

## Non-goals

- No partial execution or partial success result for a batch.
- No changes to Hue Bridge calls, provider parsing, persistence, authentication, or the allowed operation set.
- No relaxation of the single-intent safety rules.

## Approaches

1. **Preserve the single-item API and add an atomic batch overload (selected).** The current callers stay simple; compound callers can validate a complete list. The batch stops on the first invalid element and exposes no actions.
2. **Replace the single-item API with a batch-only API.** This would make the abstraction uniform, but creates unnecessary caller churn and forces one-item allocations/wrappers.
3. **Return valid actions alongside individual errors.** Rejected because callers could accidentally execute a subset of a compound user request.

## Design

- `TryCreate(TargetedHueIntent, HueResource, ...)` remains the compatibility entry point.
- `IHueActionCriterion` receives `HueActionValidationContext` (the intent and resolved resource) and returns either no result or `HueActionValidationFailure` (a sanitized category/message). The validator runs registered criteria in order; a failure stops processing before action creation.
- `IHueActionBatchCriterion` receives `HueActionBatchValidationContext` only after every item has individually produced a `HueAction`. It can reject the complete set using the same safe failure type. The initial batch criterion rejects different operations proposed for the same resource.
- Add `TryCreate(IReadOnlyList<TargetedHueIntent>, IReadOnlyList<HueResource>, out IReadOnlyList<HueAction>?, out string)`. For each intent, it finds exactly one target by ID in the supplied discovered-resource catalog, then uses the single-item pipeline.
- Empty batches succeed with an empty action list. Any absent, duplicate, or invalid target—or any failed intent validation—rejects the whole batch, returns no actions, and returns a clarification-safe error.
- Existing success/rejection logging remains sanitized. Batch validation logs only its rejection category; it does not log input values or resource names.

## Verification

- Add focused tests that prove a valid batch produces one action per intent, an invalid value produces no actions for the batch, and an unknown/duplicate target produces no actions.
- Keep existing single-intent tests green.
- Run the Hue action validator tests, full test suite, and build.
