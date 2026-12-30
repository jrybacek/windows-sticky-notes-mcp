using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using StickyNotes.Core.Repositories;

namespace StickyNotes.Mcp.Filters;

internal static class ToolErrorFilter
{
    public static McpRequestHandler<CallToolRequestParams, CallToolResult> ShowNoteErrors(
        McpRequestHandler<CallToolRequestParams, CallToolResult> next)
    {
        return async (r, c) =>
        {
            try
            {
                return await next(r, c);
            }
            catch (NoteOperationException e)
            {
                throw new McpException(e.Message, e);
            }
        };
    }
}