using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ModelContextProtocol;
using RyzenPboStudio.Mcp;

// The tools' own parameter types come from generated metadata.
var json = new System.Text.Json.JsonSerializerOptions(McpJsonUtilities.DefaultOptions);
json.TypeInfoResolverChain.Add(StudioJson.Default);

// The empty builder reads no appsettings.json from the client's folder and logs nothing to stdout, which carries the MCP messages.
var builder = Host.CreateEmptyApplicationBuilder(null);
builder.Services.AddSingleton(new StudioClient(Environment.GetEnvironmentVariable("RYZEN_PBO_STUDIO_PIPE") ?? StudioClient.DefaultPipeName));
builder.Services.AddMcpServer(o =>
    {
        o.ServerInfo = new() { Name = "ryzen-pbo-studio", Version = StudioClient.ClientVersion };
        o.ServerInstructions =
            "Controls AMD Ryzen PBO Studio on this PC. Call get_status first: it shows what is running and any test " +
            "interrupted by a crash. Unstable CO values can crash the PC, so change values in small steps and run a test after each change.";
    })
    .WithStdioServerTransport()
    .WithTools<StudioTools>(json);
await builder.Build().RunAsync();
