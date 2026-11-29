# Reset Chat Design

## Intent

Let a user start a fresh HuePilot chat session without changing Hue configuration, light state, or the selected AI approach.

## Goals

- Add a **Reset chat** button in the chat header.
- Clear displayed messages and the AI conversation history.
- Disable reset while a request is running.
- Leave the conversation area empty after reset rather than showing a welcome card.

## Non-goals

- Persisting, deleting, or otherwise changing browser preferences.
- Cancelling an in-flight request.
- Changing Hue resources or settings.

## Approach

The page owns both message and history lists, so a component-local handler can clear them directly. This preserves the existing privacy model and needs no backend/API changes.
