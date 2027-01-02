using Microsoft.Extensions.Hosting;
using System.Text;

namespace StickyNotes.Mcp.Protocol;

internal sealed class StdioService(McpServer server, IHostApplicationLifetime lifetime) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            using var input = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8);
            await using var output = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false));
            await server.RunAsync(input, output, stoppingToken);
        }
        finally
        {
            lifetime.StopApplication();
        }
    }
}