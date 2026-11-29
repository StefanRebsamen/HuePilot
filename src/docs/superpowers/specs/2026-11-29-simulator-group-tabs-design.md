# Simulator Group Tabs Design

## Intent

Make the simulator's group controls easier to browse by separating rooms and zones. Scenes are deliberately excluded from this screen.

## Goals

- Display Rooms and Zones through two tabs.
- Show Rooms by default.
- Preserve the existing light controls within each displayed group.

## Non-goals

- Persisting the active tab.
- Changing Hue simulator state, API endpoints, or scene activation.

## Approaches

- **Tabs (chosen):** One selected category is shown at a time, retaining the current single-column layout and avoiding duplicated controls.
- **Side-by-side panels:** Both categories remain visible, but this makes the existing controls cramped on narrower screens.

## Constraints

- Keep the change within the simulator UI.
- No new dependencies or browser-side secret handling.
