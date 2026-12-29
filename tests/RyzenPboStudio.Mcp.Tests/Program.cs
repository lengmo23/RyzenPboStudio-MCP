using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using RyzenPboStudio.Mcp;

// --serve: only the simulator, on the program's own pipe name, so an AI client can be tried without the program.
if (args.Contains("--serve"))
{
    await using var demo = new Simulator(StudioClient.DefaultPipeName) { TestSeconds = 20 };
    demo.Start();
    Console.WriteLine("Simulator running; press Enter to stop.");
    Console.ReadLine();
    return 0;
}

// --check-docs [repository root] only needs the tool list. A path tests a packaged EXE.
bool checkDocs = args.FirstOrDefault() == "--check-docs";
string? exe = checkDocs ? null : args.FirstOrDefault();

int passed = 0, failed = 0;
void Check(string name, bool ok, string? detail = null)
{
    if (ok) passed++; else failed++;
    if (!ok) Console.WriteLine($"FAIL {name}: {detail}");
}

string pipe = "RyzenPboStudio.McpTest." + Environment.ProcessId;
string server = Path.Combine(AppContext.BaseDirectory, "RyzenPboStudio.Mcp.dll");
await using var mcp = await McpClient.CreateAsync(new StdioClientTransport(new()
{
    Command = exe ?? "dotnet",
    Arguments = exe == null ? [server] : [],
    EnvironmentVariables = new Dictionary<string, string?> { ["RYZEN_PBO_STUDIO_PIPE"] = pipe },
}));

async Task<(bool Error, string Text)> Call(string tool, object? args = null)
{
    var values = args == null ? null : JsonSerializer.Deserialize<Dictionary<string, object?>>(JsonSerializer.Serialize(args));
    var result = await mcp.CallToolAsync(tool, values);
    return (result.IsError == true, ((TextContentBlock)result.Content[0]).Text);
}
async Task Ok(string name, string tool, object? args, string contains)
{
    var (error, text) = await Call(tool, args);
    Check(name, !error && text.Contains(contains), text);
}
async Task Fails(string name, string tool, object? args, string code)
{
    var (error, text) = await Call(tool, args);
    Check(name, error && text.StartsWith(code + ":"), text);
}

var tools = await mcp.ListToolsAsync();
if (checkDocs) return Documentation.Check(args.ElementAtOrDefault(1) ?? ".", tools);

Check("tool list", tools.Select(t => t.Name).Order().SequenceEqual(new[]
{
    "apply_cs", "apply_co", "apply_pbo", "start_align", "limit_ccd", "get_memory", "list_memory_presets", "fill_memory", "get_log", "get_monitor", "get_status", "get_test_result", "get_tuning", "start_measure", "start_test", "stop_test",
    "start_htfmax", "save_profile", "load_profile", "set_startup", "set_options", "export",
}.Order()), string.Join(", ", tools.Select(t => t.Name)));
Check("read-only hints", tools.All(t => (t.ProtocolTool.Annotations?.ReadOnlyHint == true) == (t.Name.StartsWith("get_") || t.Name.StartsWith("list_"))));
Check("no service in schema", tools.All(t => !t.JsonSchema.GetRawText().Contains("studio", StringComparison.OrdinalIgnoreCase)));

await Fails("program not running", "get_status", null, "not_connected");

var sim = new Simulator(pipe);
sim.Start();
await Ok("status", "get_status", null, "V0.0.0-sim");
await Ok("UI names", "get_status", null, "写入 BIOS");
await Ok("monitor", "get_monitor", null, "tctl_c");
await Ok("tuning", "get_tuning", null, "pbo_ceiling");
await Ok("log", "get_log", new { after = 0, limit = 5 }, "Simulator started");
await Fails("no result yet", "get_test_result", null, "not_found");

// An omitted numeric field must never become an intentional write of zero.
async Task RejectMissing(string name, string tool, object args)
{
    int before = sim.Received.Count;
    var (error, text) = await Call(tool, args);
    Check(name, error && sim.Received.Count == before, text);
}
await RejectMissing("missing core", "apply_co", new { cores = new[] { new { co = 0 } } });
await RejectMissing("missing CO", "apply_co", new { cores = new[] { new { core = 1 } } });
await RejectMissing("missing CS value", "apply_cs", new { cells = new[] { new { band = "max", temp = "high" } } });
await RejectMissing("missing alignment CO", "start_align", new { });
await RejectMissing("missing CCD", "limit_ccd", new { mhz = 4500 });
await RejectMissing("missing limit", "limit_ccd", new { ccd = 0 });
await RejectMissing("missing test name", "start_test", new { mode = "SEQ", steps = new[] { new { rounds = 1 } } });
await RejectMissing("missing memory value", "fill_memory", new { values = new[] { new { function = "Set Tcl" } } });
await Ok("explicit core and CO zero", "apply_co", new { cores = new[] { new { core = 0, co = 0 } } }, "\"verified\":true");
await Ok("explicit CS zero", "apply_cs", new { cells = new[] { new { band = "max", temp = "high", value = 0 } } }, "\"verified\":true");

await Ok("apply co", "apply_co", new { cores = new[] { new { core = 3, co = -5 } } }, "\"verified\":true");
Check("co reached the program", sim.Co[3] == -5 && sim.Co.Count(v => v != 0) == 1);
await Fails("co step", "apply_co", new { cores = new[] { new { core = 3, co = -11 } } }, "step_too_large");
await Ok("apply pbo", "apply_pbo", new { ppt = 140 }, "\"ppt\":140");
Check("omitted values are not sent", sim.Received.Last().EndsWith("\"params\":{\"ppt\":140}}"), sim.Received.Last());
await Ok("raise pbo from stock", "apply_pbo", new { ppt = 162, tdc = 120, edc = 180 }, "\"ppt\":162");
await Fails("pbo ceiling", "apply_pbo", new { ppt = 170 }, "above_ceiling");
await Ok("apply cs", "apply_cs", new { cells = new[] { new { band = "max", temp = "high", value = -3 } } }, "\"verified\":true");
await Fails("invalid CS column", "apply_cs", new { cells = new[] { new { band = "max", temp = "other", value = -3 } } }, "invalid_params");
await Fails("CS step", "apply_cs", new { cells = new[] { new { band = "max", temp = "high", value = -9 } } }, "step_too_large");
await Fails("duplicate CS cell", "apply_cs", new { cells = new[] { new { band = "max", temp = "high", value = -4 }, new { band = "max", temp = "high", value = -5 } } }, "invalid_params");
await Ok("rejected CS batch unchanged", "get_tuning", null, "\"band\":\"max\",\"temp\":\"high\",\"value\":-3");

for (int co = -10; co >= -20; co -= 5) await Ok("lower to " + co, "apply_co", new { cores = new[] { new { core = 3, co } } }, "true");
await Ok("start test", "start_test", new { mode = "SEQ", auto_adjust = true, steps = new[] { new { test = "BKT", rounds = 1, seconds = 60 }, new { test = "VT3", rounds = 1, seconds = 60 } } }, "test-sim-1");
Check("step names", sim.Received.Last().Contains("\"steps\":[{\"test\":\"BKT\",\"rounds\":1,\"seconds\":60}"), sim.Received.Last());
await Fails("write during test", "apply_co", new { cores = new[] { new { core = 0, co = -1 } } }, "busy");
await Fails("unknown result id", "get_test_result", new { id = "unknown" }, "not_found");
await Fails("measure during test", "start_measure", null, "busy");
await Ok("result running", "get_test_result", null, "\"outcome\":\"running\"");
sim.TestSeconds = 0;
await Ok("result backed off", "get_test_result", new { id = "test-sim-1" }, "\"from\":-20,\"to\":-18");
await Ok("result statistics", "get_test_result", new { id = "test-sim-1" }, "\"avg_temp_c\":78.5");
sim.TestSeconds = null;
await Ok("start again", "start_test", new { mode = "VT3" }, "test-sim-2");
await Ok("stop", "stop_test", null, "test-sim-2");
await Ok("previous result by id", "get_test_result", new { id = "test-sim-1" }, "\"outcome\":\"passed\"");

await Ok("align", "start_align", new { start_co = -20 }, "align-sim");
await Ok("align result", "get_test_result", null, "\"kind\":\"align\"");
Check("align lowered co", sim.Co[0] == -28 && sim.Co[3] == -18);
await Ok("align overshoot", "get_test_result", null, "\"core\":5,\"ccd\":0,\"freq_mhz\":5750,\"errors\":0,\"valid\":true,\"align_state\":\"low\",\"align_delta_mv\":-15");
await Ok("align fix", "apply_co", new { cores = new[] { new { core = 5, co = -27 } } }, "\"verified\":true");
await Ok("align measure", "start_measure", null, "measure-sim");
await Ok("align fixed", "get_test_result", null, "\"core\":5,\"ccd\":0,\"freq_mhz\":5750,\"errors\":0,\"valid\":true,\"align_state\":\"aligned\"");
await Fails("align range", "start_align", new { start_co = -31 }, "out_of_range");
await Ok("limit ccd", "limit_ccd", new { ccd = 0, mhz = 4500 }, "\"verified\":true");
await Ok("limit shown", "get_tuning", null, "\"mhz\":4500");
await Ok("limit one core", "limit_ccd", new { ccd = 0, mhz = 5000, cores = new[] { 3 } }, "\"verified\":true");
await Ok("core limit shown", "get_tuning", null, "{\"core\":3,\"mhz\":5000}");
await Fails("undo one core", "limit_ccd", new { ccd = 0, mhz = 0, cores = new[] { 3 } }, "invalid_params");

await Ok("options", "set_options", new { co_backoff_step = 1, close_to_tray = true }, "\"co_backoff_step\":1");
await Ok("options shown", "get_status", null, "\"close_to_tray\":true");
await Fails("options step range", "set_options", new { co_backoff_step = 6 }, "out_of_range");
await Fails("options empty", "set_options", null, "invalid_params");

await Fails("startup without profile", "set_startup", new { apply_pbo = true }, "not_saved");
await Fails("no startup setting selected", "set_startup", null, "invalid_params");
await Fails("save nothing", "save_profile", null, "invalid_params");
await Fails("false does not save", "save_profile", new { co = false }, "invalid_params");
await Fails("load nothing", "load_profile", new { pbo = false }, "invalid_params");
await Fails("no saved CO", "set_startup", new { apply_pbo = true }, "not_saved");
await Ok("save CS", "save_profile", new { cs = true }, "\"band\":\"max\",\"temp\":\"high\",\"value\":-3");
await Ok("save profile", "save_profile", new { co = true, pbo = true }, "\"ppt\":162");
var saved = await Call("load_profile", new { pbo = true });
Check("saved PBO excludes Scalar", !saved.Error && saved.Text.Contains("\"ppt\":162") && !saved.Text.Contains("scalar"), saved.Text);
await Ok("load profile", "load_profile", new { co = true }, "\"co\":[-28");
await Ok("startup", "set_startup", new { apply_pbo = true, limit_ccds = true }, "\"limit_ccds\":true");
await Ok("startup shown", "get_status", null, "\"startup\":{\"apply_pbo\":true");
await Ok("undo limit", "limit_ccd", new { ccd = 0, mhz = 0 }, "\"verified\":true");
await Fails("startup without limit", "set_startup", new { limit_ccds = true }, "not_saved");
async Task<string> StartHtfmax()
{
    var (_, text) = await Call("start_htfmax");
    using var reply = JsonDocument.Parse(text);
    return reply.RootElement.GetProperty("id").GetString()!;
}
string first = await StartHtfmax(), second = await StartHtfmax();
Check("unique measurement IDs", first != second);
await Ok("most recent measurement", "get_status", null, $"\"last_id\":\"{second}\"");
await Ok("HTFmax result", "get_test_result", new { id = first }, "\"onset_c\":72");
await Ok("previous measurement", "get_test_result", new { id = first }, $"\"id\":\"{first}\"");
await Ok("export", "export", new { what = "spd" }, "spd");
await Fails("export unknown", "export", new { what = "log" }, "invalid_params");

await Ok("memory", "get_memory", null, "\"dram_high_voltage\":\"limited\"");
await Ok("memory presets", "list_memory_presets", null, "Sim/6400-CL28");
await Fails("no memory targets", "fill_memory", null, "invalid_params");
await Fails("multiple memory sources", "fill_memory", new { profile = 1, preset = "Sim/6000-CL30" }, "invalid_params");
await Ok("voltage alone lacks CPU VDDIO", "fill_memory", new { values = new[] { new { function = "Set VDDIO", value = "1.35" } } }, "\"needs_cpu_vddio\":true");
await Ok("fill profile", "fill_memory", new { profile = 1 }, "\"written_to_bios\":false");
await Ok("profile fills CPU VDDIO", "fill_memory", new { profile = 1 }, "\"needs_cpu_vddio\":false");
await Ok("values lack CPU VDDIO", "fill_memory", new { values = new[] { new { function = "Set Mem Clock", value = "6000" } } }, "\"needs_cpu_vddio\":true");
await Ok("values with CPU VDDIO", "fill_memory", new { values = new[] { new { function = "Set Mem Clock", value = "6000" }, new { function = "Set APU VDDIO", value = "1.40" } } }, "\"needs_cpu_vddio\":false");
await Ok("fill preset and value", "fill_memory", new { preset = "Sim/6000-CL30", values = new[] { new { function = "Set Tcl", value = "32" } } }, "\"target\":\"32\"");
await Ok("targets shown", "get_memory", null, "\"target\":\"DDR5-6000\"");
await Fails("fill high voltage", "fill_memory", new { preset = "Sim/6400-CL28" }, "voltage_unconfirmed");
await Ok("fill confirmed", "fill_memory", new { preset = "Sim/6400-CL28", confirm_high_voltage = true }, "1.500");
await Fails("fill unknown", "fill_memory", new { preset = "none" }, "not_found");

string config = Path.Combine(Path.GetTempPath(), $"RyzenPboStudio.McpTest.{Environment.ProcessId}.json");
File.WriteAllText(config, "\uFEFF{\r\n  \"format\": \"RyzenPboStudio.MemoryConfig\",\r\n  \"label\": \"内存\"\r\n}");
await Ok("fill from file", "fill_memory", new { file = config }, "\"written_to_bios\":false");
Check("file content sent", JsonDocument.Parse(sim.Received.Last()).RootElement.GetProperty("params").GetProperty("config").GetString() == "{\"format\":\"RyzenPboStudio.MemoryConfig\",\"label\":\"内存\"}", sim.Received.Last());
File.WriteAllText(config, "{");
await Fails("broken file", "fill_memory", new { file = config }, "invalid_params");
File.WriteAllText(config, JsonSerializer.Serialize(new { format = "x", pad = new string('a', 50_000) }));
await Fails("file too large", "fill_memory", new { file = config }, "invalid_params");
File.Delete(config);
await Fails("missing file", "fill_memory", new { file = config }, "invalid_params");
await Fails("relative path", "fill_memory", new { file = "a.json" }, "invalid_params");
await Fails("oversized UTF-8 request", "fill_memory", new { preset = new string('测', 22_000) }, "invalid_params");
Check("oversized request not forwarded", sim.Received.All(r => !r.Contains("测测测")));

sim.TestSeconds = 0;
await Ok("custom backoff step", "set_options", new { co_backoff_step = 3 }, "\"co_backoff_step\":3");
await Ok("two unstable cores", "apply_co", new { cores = new[] { new { core = 1, co = -23 }, new { core = 3, co = -20 } } }, "\"verified\":true");
await Ok("custom test", "start_test", new { mode = "BKT", scope = "custom", cores = new[] { 3 } }, "test-sim");
await Ok("custom backoff", "get_test_result", null, "\"from\":-20,\"to\":-17");
Check("backoff only in scope", sim.Co[1] == -23 && sim.Co[3] == -17);
await Ok("manual adjustment off", "start_test", new { mode = "BKT", auto_adjust = false }, "test-sim");
await Ok("manual error", "get_test_result", null, "\"outcome\":\"core_error\"");
Check("manual error leaves CO unchanged", sim.Co[1] == -23);
for (int i = 0; i < 3; i++) await StartHtfmax();
await Fails("expired result", "get_test_result", new { id = "test-sim-1" }, "not_found");
await Ok("tenth latest result", "get_test_result", new { id = "test-sim-2" }, "\"outcome\":\"stopped\"");

sim.Enabled = false;
await Fails("switched off", "get_status", null, "not_allowed");
await Fails("write switched off", "fill_memory", new { profile = 1 }, "not_allowed");
Check("write not sent after refused preflight", sim.Received.Last().Contains("get_log"));
sim.Enabled = true;

// A reply for a different request cannot confirm a write or a preflight check.
sim.WrongReplyId = "get_log";
await Fails("bad preflight", "apply_co", new { cores = new[] { new { core = 0, co = -1 } } }, "invalid_reply");
Check("no write after bad preflight", sim.Received.Last().Contains("get_log"));
sim.WrongReplyId = "apply_co";
await Fails("bad write reply", "apply_co", new { cores = new[] { new { core = 0, co = -1 } } }, "invalid_reply");
await Ok("reconnect after bad reply", "get_status", null, "V0.0.0-sim");

// A write whose reply is lost is reported, not repeated.
int writes = sim.Received.Count(r => r.Contains("apply_co"));
sim.DropBeforeReply = "apply_co";
await Fails("lost reply", "apply_co", new { cores = new[] { new { core = 0, co = -1 } } }, "connection_lost");
Check("write sent once", sim.Received.Count(r => r.Contains("apply_co")) == writes + 1);
await Ok("connected again", "get_status", null, "V0.0.0-sim");
sim.DropBeforeReply = "get_tuning";
await Ok("read is repeated", "get_tuning", null, "pbo_ceiling");

// The program restarts between two calls: the write goes to the new instance, once.
await sim.DisposeAsync();
await Fails("program closed", "get_status", null, "not_connected");
sim = new Simulator(pipe);
sim.Start();
await Ok("reconnect", "get_status", null, "V0.0.0-sim");
await sim.DisposeAsync();
sim = new Simulator(pipe);
sim.Start();
await Ok("write after restart", "apply_co", new { cores = new[] { new { core = 1, co = -2 } } }, "\"verified\":true");
Check("written once after restart", sim.Received.Count(r => r.Contains("apply_co")) == 1 && sim.Co[1] == -2);
await sim.DisposeAsync();

sim = new Simulator(pipe) { Protocol = 2 };
sim.Start();
await Fails("protocol mismatch", "get_status", null, "protocol_mismatch");
await sim.DisposeAsync();

Console.WriteLine($"{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;
