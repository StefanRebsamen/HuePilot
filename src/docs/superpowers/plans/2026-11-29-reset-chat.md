# Reset Chat Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a header control that resets the displayed HuePilot conversation and AI history.

**Architecture:** The Home component already owns both conversation lists, so a component-local event handler will clear them without changing services or browser preferences. The empty conversation section remains intentionally blank.

**Tech Stack:** .NET 10, Blazor Server interactive components.

**Spec:** `docs/superpowers/specs/2026-11-29-reset-chat-design.md`

## Global Constraints

- Do not change browser preferences, Hue resources, or configuration.
- Do not cancel an in-flight request.
- Do not show a welcome card after reset.

## Review Focus

- Reset is disabled while a request runs, preventing a partial reset of an in-flight exchange; inspect component markup.
- Reset clears both lists, so the next AI request has no former chat context; cover through the handler’s direct list operations in Task 1.

---

### Task 1: Reset-chat control

**Files:**
- Modify: `HuePilot/Components/Pages/Home.razor`

**Interfaces:**
- Consumes: component-local `_messages`, `_history`, and `_busy` state.
- Produces: `ResetChat()` event handler.

- [ ] **Step 1: Add a lightweight render-contract check if existing Home-page test infrastructure supports it**

Assert that the rendered page includes a **Reset chat** control. Do not add a test dependency solely for this UI control.

- [ ] **Step 2: Implement `ResetChat()` in `Home.razor`**

Clear `_messages`, `_history`, and any unsent request text. Add a header **Reset chat** button bound to this handler and disabled when `_busy` is true. Remove the empty-conversation welcome card.

- [ ] **Step 3: Run the relevant tests and build**

Run: `dotnet test HuePilot.sln --no-restore`

Expected: PASS.

Run: `dotnet build HuePilot.sln --no-restore`

Expected: successful build with no compilation errors.
