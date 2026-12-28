# To do

Ideas that aren't decided or scheduled yet.

## Mark the NuGet package as an MCP server

Microsoft's MCP server template sets the package type to `McpServer` and includes a `.mcp/server.json`, which describes the server and how to run it. This package has neither.

- **For:** the package would be easier to find on NuGet.
- **Against:** it's another file to keep in step with each release, because `server.json` holds the version twice.

If we do it:

1. Add `<PackageType>McpServer</PackageType>` to [StickyNotes.Mcp.csproj](src/StickyNotes.Mcp/StickyNotes.Mcp.csproj), and pack `.mcp/server.json` into `/.mcp/`.
2. Set both versions in `server.json` from the release tag, so nobody has to remember them.
3. Expect both in every MCP server we publish, not only this one.

The template is [Microsoft.McpServer.ProjectTemplates](https://www.nuget.org/packages/Microsoft.McpServer.ProjectTemplates).
