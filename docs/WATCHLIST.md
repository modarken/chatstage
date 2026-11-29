# Watch list

Things outside ChatStage worth tracking, and what we plan to do about them.

## Microsoft.AspNetCore.Components.AI

Microsoft's Blazor AI chat components. Experimental: `0.1.0-preview`, shipped with .NET 11 RC1. Built on the same
AG-UI .NET SDK and Microsoft Agent Framework hosting that ChatStage uses.

Source: [Build agentic UI with Blazor](https://devblogs.microsoft.com/dotnet/build-agentic-ui-blazor) (Dan Roth,
BRK023).

**Plan:** keep ChatStage's API and server (approval binding, sessions). After .NET 11 GA, or once the package leaves
experimental, prototype it as an optional second renderer behind `<ChatStageChat>`, so consumers could switch without
code changes. Then decide.

## MCP C# SDK v2

[What's new in the MCP C# SDK](https://www.youtube.com/watch?v=ydqzvPkTPxw) (.NET Conf 2026): MCP Apps (tools that
return interactive UI) and elicitation. Relevant to the parked generative-UI idea (branch `idea/generative-ui`).
