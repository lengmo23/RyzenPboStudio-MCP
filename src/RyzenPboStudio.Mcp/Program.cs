using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ModelContextProtocol;
using RyzenPboStudio.Mcp;

// Reject misspelled fields inside typed arguments such as steps and cores.
var json = new System.Text.Json.JsonSerializerOptions(McpJsonUtilities.DefaultOptions)
{
    UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
};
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
    .WithRequestFilters(filters => filters.AddCallToolFilter(StudioTools.CheckArguments))
    .WithTools<StudioTools>(json);
await builder.Build().RunAsync();
