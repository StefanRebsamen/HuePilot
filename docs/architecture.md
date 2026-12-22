# HuePilot architecture

HuePilot keeps AI interpretation, Hue access, and action safety in separate application-owned boundaries. Provider output is always untrusted data; only the application may resolve a discovered resource and create an executable Hue action.

## Components and trust boundaries

```mermaid
flowchart LR
    User[User] --> UI[Blazor chat UI]
    UI --> Conversation[HueConversationService]

    Conversation -->|discover catalog| HueService[IHueService]
    HueService --> Bridge[Hue Bridge API v2]

    Conversation --> Parser[IIntentParser]
    Parser --> Provider[OpenAI Responses API<br/>JSON output or tool calling]
    Provider -->|untrusted proposal| Resolver[HueIntentResolver]
    Resolver -->|catalog-grounded HueIntent or clarification| Conversation

    Conversation --> Validator[HueActionValidator]
    Validator -->|validated HueAction only| HueService
```

- The browser never receives Bridge credentials or calls the Bridge directly.
- `IHueService` is the sole Hue boundary. It can use the real Bridge adapter or the in-memory demo implementation.
- `IIntentParser` isolates provider-specific structured output and tool-calling behavior. Both OpenAI parsers use the Responses API with provider response storage disabled; the tool loop carries output items and encrypted reasoning context in memory between turns.
- `HueIntentResolver` converts provider claims into IDs from the current, server-discovered catalog or returns a clarification.
- `HueActionValidator` owns the final allowlist and value checks before a mutation can execute.

## Request and action flow

```mermaid
flowchart TD
    Request[User request] --> Plan[HueConversationService plans request]
    Plan --> Catalog[Discover current Hue catalog]
    Catalog --> Parse[IIntentParser interprets request]
    Parse --> Proposal[Untrusted provider proposal]
    Proposal --> Resolve[HueIntentResolver checks ID, name, type, and group]
    Resolve -->|unknown, ambiguous, or unsupported| Clarify[Ask for clarification]
    Clarify --> NoAction[Execute nothing]
    Resolve -->|catalog-grounded HueIntent| Validate[HueActionValidator checks actions and batch]
    Validate -->|any action fails| Clarify
    Validate -->|complete batch passes| Display[Display proposed action]
    Display --> Execute[Execute validated HueAction through IHueService]
    Execute --> Result[Show completion result]
```

The current UI displays a valid mutation plan and executes it without a separate confirmation step. `ListResources` and clarification requests do not create mutation actions. Status requests read the resolved resource through `IHueService`; only allowed mutation actions proceed to execution.

## Validation pipeline

The application validates twice for complementary purposes. The resolver rejects provider claims that cannot be grounded in the discovered catalog. During planning, the action validator rechecks every executable request and enforces batch safety before the UI displays and executes the plan. Execution does not refresh the catalog or revalidate the plan.

```mermaid
flowchart TD
    Proposal[Untrusted provider proposal] --> Resolve[Resolve against current Hue catalog]
    Resolve -->|unknown, ambiguous, conflicting claim| Clarify[Clarification; no action]
    Resolve -->|exact target and supported intent| Target

    subgraph PerAction[Per-action criteria]
        Target[Target matches intent]
        Brightness[Brightness is within range]
        Color[Color is allowlisted and well formed]
        ResourceType[Resource type supports operation]
        Scene[Scene operations target scenes only]
        Target -->|pass| Brightness
        Brightness -->|pass| Color
        Color -->|pass| ResourceType
        ResourceType -->|pass| Scene
    end

    Target -->|failure| Reject[Reject entire request; no action]
    Brightness -->|failure| Reject
    Color -->|failure| Reject
    ResourceType -->|failure| Reject
    Scene -->|failure| Reject
    Scene -->|pass| Conflict

    subgraph Batch[Batch criteria]
        Conflict[No conflicting operations for one target]
    end

    Conflict -->|failure| Reject
    Conflict -->|all pass| Actions[Create HueAction collection]
    Actions --> Execute[Execute through IHueService]
```

For a multi-action request, validation is atomic: a single per-action or batch failure prevents every mutation in that request. Actions execute only after the complete collection has passed validation.

## Session behavior

Chat messages and AI follow-up context are held in the server-interactive page for the current browser session only. **Reset chat** clears the displayed messages and that context without altering Hue state, Bridge configuration, or the selected AI approach. No chat history is persisted.
