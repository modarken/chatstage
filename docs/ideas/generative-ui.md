# Idea: generative UI

Status: idea, parked for later. Nothing is built yet.

## What

The agent describes a piece of UI as data: a form, a table, a chart, a
checklist, a card with buttons. ChatStage turns that description into real
controls, picked from a component catalog. The catalog holds ChatStage's
built-in components plus whatever components each app registers itself.
When the user clicks or types in those controls, the result goes back to the
agent over AG-UI.

It is safe by design. The agent can only pick from components the app already
knows about and fill in their data. It never sends code, and ChatStage never
runs any.

This would most likely ship as a sibling package (for example
`ChatStage.Ui`), not in the core package.

## Build on existing standards

We should not invent our own format. Candidates:

- **A2UI** (Google): a declarative spec for agents to describe UI components.
- **MCP Apps**: an MCP extension where tools return interactive UI.
- **AG-UI generative UI**: AG-UI's own support for agent-driven UI.

All three are new and still changing. The first step is a short research
pass: how mature each one is, whether it has .NET support, and which one
ChatStage should build on.

## Examples that motivate it

1. **BidSentinel**: "compare these three Dyson vacuums" shows a side-by-side
   table with price including fees, retail estimate, a deal gauge, condition
   and end time. Each column has a Watch button and a max-bid field.
2. **holicron**: "schedule dinner next week" shows an event form already
   filled in: date, time, invitees, location, and free time slots you can
   click. A Create button makes the event.
3. **Sage**: "best route to farm X" shows a checklist and a list of
   waypoints, each with a "copy /way command" button.

## Rough plan

1. Research the standards and pick one.
2. Build the component catalog and the renderer.
3. Wire the action round-trip (clicks and input back to the agent) over AG-UI.
4. Try it in one consumer first: the BidSentinel compare table.
5. Release through ChatStage's normal release process.

## Open questions

- Which standard to build on?
- How do we version the component catalog, so agents and apps agree on what
  exists?
- How does styling work with ChatStage's headless layout APIs?
