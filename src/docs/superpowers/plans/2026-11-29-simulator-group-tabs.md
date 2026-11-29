# Simulator Group Tabs Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Separate simulator rooms and zones into accessible tabs and remove the scenes section.

**Architecture:** Keep the selected group category as component-local state in `Home.razor`. The existing room/zone group-card markup remains the single rendering path and receives the selected collection; scoped CSS styles the new tab control.

**Tech Stack:** .NET 10, Blazor Server interactive components, xUnit.

**Spec:** `docs/superpowers/specs/2026-11-29-simulator-group-tabs-design.md`

## Global Constraints

- Keep the change within the simulator UI.
- No new dependencies or browser-side secret handling.
- Do not persist the active tab.

## Review Focus

- Initial server-rendered HTML selects Rooms and contains no scene heading or controls; cover in `HueV2EndpointTests`.
- Both Rooms and Zones tab controls have accessible labels and selected-state semantics; inspect component markup in Task 1.
- A tab switch does not recreate or change light state; the change stays restricted to the displayed collection.

---

### Task 1: Simulator group tab UI

**Files:**
- Modify: `HuePilot.Simulator/Components/Pages/Home.razor`
- Modify: `HuePilot.Simulator/Components/Pages/Home.razor.css`
- Test: `HuePilot.Simulator.Tests/HueV2EndpointTests.cs`

**Interfaces:**
- Consumes: `SimulatorSnapshot.Rooms` and `SimulatorSnapshot.Zones`.
- Produces: Component-local selected-tab state that filters rendered group cards.

- [ ] **Step 1: Write the failing dashboard HTML test**

Add a test that requests `/` and asserts the default Rooms tab is selected, a Zones tab is exposed, Room labels are present, and the Scenes heading is absent.

- [ ] **Step 2: Run the simulator test project to verify the new test fails**

Run: `dotnet test HuePilot.Simulator.Tests/HuePilot.Simulator.Tests.csproj --no-restore`

Expected: FAIL because the tab markup and omitted scenes behavior do not exist.

- [ ] **Step 3: Implement component-local group-tab selection in `Home.razor`**

Add Rooms and Zones buttons with appropriate accessible selected state, default the state to Rooms, select either `Snapshot.Rooms` or `Snapshot.Zones` for the existing group cards, and remove the Scenes section and its activation method.

- [ ] **Step 4: Add scoped tab-control styling in `Home.razor.css`**

Style the tab row and visually distinguish the selected tab while retaining the existing card and control styles.

- [ ] **Step 5: Run simulator tests to verify the UI behavior contract**

Run: `dotnet test HuePilot.Simulator.Tests/HuePilot.Simulator.Tests.csproj --no-restore`

Expected: PASS.

- [ ] **Step 6: Build the solution**

Run: `dotnet build HuePilot.sln --no-restore`

Expected: successful build with no compilation errors.
