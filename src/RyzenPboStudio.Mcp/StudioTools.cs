using System.ComponentModel;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace RyzenPboStudio.Mcp;

// Missing constructor arguments otherwise become defaults such as core 0 or CO 0.
public sealed record CoreCo(
    [property: JsonRequired, Description("Physical core number as shown in the program, from 0")] int Core,
    [property: JsonRequired, Description("New CO in counts. More negative means lower voltage")] int Co);

public sealed record CsCell(
    [property: JsonRequired, Description("Frequency band: min, low, med, high or max")] string Band,
    [property: JsonRequired, Description("Temperature column: low, med or high")] string Temp,
    [property: JsonRequired, Description("New Curve Shaper value")] int Value);

public sealed record TestStep(
    [property: JsonRequired, Description("Test name, one of the single tests")] string Test,
    [property: Description("Rounds, 1 to 1000")] int? Rounds = null,
    [property: Description("Seconds per round, 1 to 3600")] int? Seconds = null);

public sealed record MemValue(
    [property: JsonRequired, Description("Setting name exactly as in get_memory, e.g. \"Set Tcl\"")] string Function,
    [property: JsonRequired, Description("Value as get_memory shows it, e.g. \"30\", \"1.35\" (volts) or \"6000\" (MT/s)")] string Value);

/// <summary>One tool per method of the program's control interface. The program enforces permissions and hardware limits.</summary>
[McpServerToolType]
public sealed class StudioTools(StudioClient studio)
{
    private async Task<CallToolResult> Run(string method, JsonObject? args, bool readOnly, CancellationToken ct)
    {
        try { return Text(await studio.CallAsync(method, args, readOnly, ct), false); }
        catch (StudioException e) { return Text($"{e.Code}: {e.Message}", true); }
    }

    private static CallToolResult Text(string text, bool error) => new() { Content = [new TextContentBlock { Text = text }], IsError = error };

    // The SDK binds only the arguments it recognizes. Reject typos before it can forward a partial write.
    internal static McpRequestHandler<CallToolRequestParams, CallToolResult> CheckArguments(
        McpRequestHandler<CallToolRequestParams, CallToolResult> next) => async (request, ct) =>
    {
        if (request.MatchedPrimitive is McpServerTool tool && request.Params?.Arguments is { Count: > 0 } args)
        {
            var fields = tool.ProtocolTool.InputSchema.GetProperty("properties");
            foreach (string key in args.Keys)
            {
                if (fields.TryGetProperty(key, out _)) continue;
                string names = string.Join(", ", fields.EnumerateObject().Select(f => f.Name));
                string hint = names.Length == 0 ? "This tool takes no arguments." : $"Supported arguments: {names}.";
                return Text($"invalid_params: Unknown argument '{key}' for {tool.ProtocolTool.Name}. {hint}", true);
            }
        }
        return await next(request, ct);
    };

    [McpServerTool(Name = "get_status", ReadOnly = true, OpenWorld = false)]
    [Description("CPU and cores, the running test or measurement, an interrupted test, a test cut off by a crash that the user handed over to AI (handed_over_test), the last CO write, the startup switches, the program options, and why a test or write is blocked right now (blocked_by). labels maps English names of app controls to the names shown in the app; lang_file is the language file for looking up others, null in English. Call this first, and again after any crash, restart or lost connection.")]
    public Task<CallToolResult> GetStatus(CancellationToken ct) => Run("get_status", null, true, ct);

    [McpServerTool(Name = "get_monitor", ReadOnly = true, OpenWorld = false)]
    [Description("Latest CPU readings are under data. If edc_estimated is true, label edc_a as an estimate. edc_raw_a is the raw reading, edc_limit_a the configured limit. htf_limited indicates HTFmax throttling and htf_cap_mhz is the current cap. bclk_mhz is the real core clock reference (BCLK2), above 100.2 with a raised base clock. fmax_mhz is relative to 100 MHz. When stale is true, show the app window and wait for a fresh sample.")]
    public Task<CallToolResult> GetMonitor(CancellationToken ct) => Run("get_monitor", null, true, ct);

    [McpServerTool(Name = "get_tuning", ReadOnly = true, OpenWorld = false)]
    [Description("CO in counts by physical core, PBO limits, Curve Shaper, CCD limits and writable ranges. Use enabled core numbers even when there are gaps. Check live pbo and limits.pbo_ceiling per field. Never treat null as 0. From 4.1.2, pbo_status distinguishes unsupported limits from read failures, unknown layouts and invalid data.")]
    public Task<CallToolResult> GetTuning(CancellationToken ct) => Run("get_tuning", null, true, ct);

    [McpServerTool(Name = "get_log", ReadOnly = true, OpenWorld = false)]
    [Description("Omit after for the latest lines. To continue, pass next_after as after. Use limit for page size. Continue while next_after advances and is below last_seq. A positive missed count indicates a gap.")]
    public Task<CallToolResult> GetLog(
        [Description("Return lines after this sequence number")] long? after = null,
        [Description("Number of lines, 1 to 500, default 100")] int? limit = null,
        CancellationToken ct = default) => Run("get_log", StudioJson.Args(("after", after), ("limit", limit)), true, ct);

    [McpServerTool(Name = "get_test_result", ReadOnly = true, OpenWorld = false)]
    [Description("Pass the id from start_* on every poll. Read test.outcome, test.events, test.co and test.stats. A pass applies to the final CO. Check stage temperatures separately. When max_edc_estimated is true, max_edc_a is the largest estimate. max_edc_raw_a is the independent raw maximum. From Studio 4.1.2, test.core_stats includes per-core CO steps across resumes. Distinguish named errors from group backoffs. For measurements read measurement.outcome, cores or htfmax. A completed alignment can include measurement.alignment_chart with before and after values by CCD. Poll only while the matching task runs. After sleep check get_status and get_tuning.")]
    public Task<CallToolResult> GetTestResult(
        [Description("ID from start_test, start_measure, start_align or start_htfmax. Omit for the latest of up to 10 results since the app started")] string? id = null,
        CancellationToken ct = default) => Run("get_test_result", StudioJson.Args(("id", id)), true, ct);

    [McpServerTool(Name = "start_test", Destructive = true, OpenWorld = false)]
    [Description("Starts a y-cruncher stress test and returns its id at once; follow it with get_test_result. Can crash the PC when CO is unstable.")]
    public Task<CallToolResult> StartTest(
        [Description("Single test BKT, BBP, SFTv4, SNT, SVT, FFTv4, N63 or VT3; YC018 (Pi benchmark); SEQ (tests one after another); COMBO (tests mixed)")] string mode,
        [Description("Seconds per round, 1 to 3600. Not for SEQ or YC018")] int? seconds = null,
        [Description("Rounds, 1 to 1000. Not for SEQ")] int? rounds = null,
        [Description("all (default), ccd, each_ccd or custom")] string? scope = null,
        [Description("CCD number for scope ccd, from 0")] int? ccd = null,
        [Description("Physical cores for scope custom")] int[]? cores = null,
        [Description("true (default): the program raises CO of failing cores and repeats. false: stop at the first error and leave CO alone")] bool? auto_adjust = null,
        [Description("2 to 6 steps for SEQ; omit to use the plan saved in the program")] TestStep[]? steps = null,
        [Description("At least 2 tests for COMBO; omit to use the plan saved in the program")] string[]? tests = null,
        CancellationToken ct = default) =>
        Run("start_test", StudioJson.Args(("mode", mode), ("seconds", seconds), ("rounds", rounds), ("scope", scope), ("ccd", ccd), ("cores", cores), ("auto_adjust", auto_adjust), ("steps", steps), ("tests", tests)), false, ct);

    [McpServerTool(Name = "stop_test", Destructive = false, OpenWorld = false)]
    [Description("Stops the running test, measurement, HTFmax test or voltage alignment, also one started by the user. Ask before stopping the user's: running.source in get_status tells who started it.")]
    public Task<CallToolResult> StopTest(CancellationToken ct) => Run("stop_test", null, false, ct);

    [McpServerTool(Name = "start_measure", Destructive = false, OpenWorld = false)]
    [Description("Measures frequency, effective frequency and voltage of each core under a single-core load and returns an id at once; read the rows with get_test_result. After a voltage alignment the rows also carry align_state and align_delta_mv. Changes no settings.")]
    public Task<CallToolResult> StartMeasure(CancellationToken ct) => Run("start_measure", null, false, ct);

    [McpServerTool(Name = "start_htfmax", Destructive = true, OpenWorld = false)]
    [Description("Heats the CPU with a load that rises over 4 minutes and records how the frequency limit falls with temperature, up to 6 minutes. Returns an id for get_test_result. measurement.htfmax contains onset_c (null if no limiting was observed) and the limit at each temperature. Changes no settings, but can crash the PC when CO is unstable. Keep the window visible on 4.1.0. From 4.1.1 sampling continues in the tray.")]
    public Task<CallToolResult> StartHtfmax(CancellationToken ct) => Run("start_htfmax", null, false, ct);

    [McpServerTool(Name = "apply_co", Destructive = true, OpenWorld = false)]
    [Description("Writes CO for the listed cores and leaves the others unchanged. Each core can go at most 5 lower per call. Check verified and the returned co. Recheck get_tuning after sleep or a restart.")]
    public Task<CallToolResult> ApplyCo([Description("Cores to change")] CoreCo[] cores, CancellationToken ct) =>
        Run("apply_co", StudioJson.Args(("cores", cores)), false, ct);

    [McpServerTool(Name = "apply_pbo", Destructive = true, OpenWorld = false)]
    [Description("Writes only requested fields within limits.pbo_ceiling. Check verified, failed and each returned pbo value against fresh readings. From 4.1.2, verification reports each requested limit's command and readback result. Older versions can report verified even on mismatch. Report unavailable and mismatched values separately. Do not repeat writes to force a match.")]
    public Task<CallToolResult> ApplyPbo(
        [Description("Fmax in MHz, a multiple of 25. Check pbo.fmax and limits.pbo_ceiling.fmax before requesting a change")] int? fmax = null,
        [Description("PPT in W")] int? ppt = null,
        [Description("EDC in A")] int? edc = null,
        [Description("TDC in A")] int? tdc = null,
        [Description("PBO Scalar, 1 to 10")] int? scalar = null,
        CancellationToken ct = default) => Run("apply_pbo", StudioJson.Args(("fmax", fmax), ("ppt", ppt), ("edc", edc), ("tdc", tdc), ("scalar", scalar)), false, ct);

    [McpServerTool(Name = "apply_cs", Destructive = true, OpenWorld = false)]
    [Description("Writes Curve Shaper cells and leaves the others unchanged; Ryzen 9000 only. Each cell can go at most 5 lower per call.")]
    public Task<CallToolResult> ApplyCs([Description("Cells to change")] CsCell[] cells, CancellationToken ct) =>
        Run("apply_cs", StudioJson.Args(("cells", cells)), false, ct);

    [McpServerTool(Name = "start_align", Destructive = true, OpenWorld = false)]
    [Description("Starts Voltage Alignment and returns an id and max_seconds. It sets all enabled cores to start_co, then lowers CO automatically, often by more than 5. Keep the PC idle. It can crash and still needs stability testing. When done, compare measurement.alignment_chart.ccds when available and check align_state per CCD before individual repairs. Count high and low together across enabled cores, including those at co_min. align_delta_mv is a voltage difference in mV.")]
    public Task<CallToolResult> StartAlign(
        [Description("CO every core starts from, -30 to 30. 0 is conservative, -10 medium, -20 aims for the lowest voltage")] int start_co,
        CancellationToken ct) => Run("start_align", StudioJson.Args(("start_co", start_co)), false, ct);

    [McpServerTool(Name = "limit_ccd", Destructive = true, OpenWorld = false)]
    [Description("Limits the maximum frequency of one CCD, or only of some of its cores, until the PC restarts, or for good with set_startup; takes about 15 seconds. With cores, the other cores keep their limit; give a core a higher mhz to release it. mhz 0 undoes the limit AI set, also after the program restarted. Ryzen 7000 / 9000 with CPPC only. A limit set by the user cannot be changed.")]
    public Task<CallToolResult> LimitCcd(
        [Description("CCD number, from 0")] int ccd,
        [Description("Limit in MHz, 3000 to 7000, or 0 to undo the limit AI set on the whole CCD")] int mhz,
        [Description("Normally omitted: the limit is meant for the whole CCD. Physical cores of this CCD, only when the user asks to limit single cores; not a fix for cores that fail a test")] int[]? cores = null,
        CancellationToken ct = default) => Run("limit_ccd", StudioJson.Args(("ccd", ccd), ("mhz", mhz), ("cores", cores)), false, ct);

    [McpServerTool(Name = "save_profile", Destructive = true, OpenWorld = false)]
    [Description("Set at least one of co, pbo or cs to true. Replaces the selected profiles with live settings. Save only tested values with user approval. On read_failed, check get_tuning and get_log before trying again. Verify the saved values against the tested settings before enabling startup apply.")]
    public Task<CallToolResult> SaveProfile(
        [Description("Save CO")] bool? co = null,
        [Description("Save supported Fmax, PPT, EDC and TDC limits. Scalar is excluded. From 4.1.2 all supported limits must be readable.")] bool? pbo = null,
        [Description("Save Curve Shaper")] bool? cs = null,
        CancellationToken ct = default) => Run("save_profile", StudioJson.Args(("co", co), ("pbo", pbo), ("cs", cs)), false, ct);

    [McpServerTool(Name = "load_profile", Destructive = false, OpenWorld = false)]
    [Description("Set at least one of co, pbo or cs to true. Loads the selected values into the editors and returns the saved profiles. Leaves the CPU unchanged. A null profile means that part has no saved values.")]
    public Task<CallToolResult> LoadProfile(
        [Description("Load CO")] bool? co = null,
        [Description("Load Fmax, PPT, EDC and TDC")] bool? pbo = null,
        [Description("Load Curve Shaper")] bool? cs = null,
        CancellationToken ct = default) => Run("load_profile", StudioJson.Args(("co", co), ("pbo", pbo), ("cs", cs)), false, ct);

    [McpServerTool(Name = "set_startup", Destructive = true, OpenWorld = false)]
    [Description("Switches what the program writes after each Windows sign-in; omitted switches stay unchanged. Returns the values it will write: check them against the tested ones. Ask the user before changing either switch. On 4.1.1 and later, startup PBO can also restore reset values after idle sleep.")]
    public Task<CallToolResult> SetStartup(
        [Description("Write the saved CO, Curve Shaper and PBO at startup. Needs a saved CO")] bool? apply_pbo = null,
        [Description("Write the CCD frequency limits now in effect at startup")] bool? limit_ccds = null,
        CancellationToken ct = default) => Run("set_startup", StudioJson.Args(("apply_pbo", apply_pbo), ("limit_ccds", limit_ccds)), false, ct);

    [McpServerTool(Name = "set_options", Destructive = false, OpenWorld = false)]
    [Description("Changes program options and saves them at once; omitted ones stay unchanged. Ask the user first. Expert mode and MCP control can only be switched by the user.")]
    public Task<CallToolResult> SetOptions(
        [Description("How far the program raises CO after an error in auto_adjust tests and crash recovery, 1 to 5")] int? co_backoff_step = null,
        [Description("Ask before the program exits")] bool? confirm_exit = null,
        [Description("Close the window to the tray. Sampling pauses when hidden, except during tests and measurements from 4.1.1 onward")] bool? close_to_tray = null,
        [Description("Stay in the tray when started at Windows sign-in")] bool? hide_at_startup = null,
        [Description("Check for updates when the program starts")] bool? check_updates = null,
        CancellationToken ct = default) =>
        Run("set_options", StudioJson.Args(("co_backoff_step", co_backoff_step), ("confirm_exit", confirm_exit), ("close_to_tray", close_to_tray), ("hide_at_startup", hide_at_startup), ("check_updates", check_updates)), false, ct);

    [McpServerTool(Name = "export", Destructive = false, OpenWorld = false)]
    [Description("Writes a file and returns its path; existing files are kept.")]
    public Task<CallToolResult> Export(
        [Description("memory: the targets of the MEMORY page as a config file, which then also appears in list_memory_presets. spd: the full SPD report of the memory modules as text")] string what,
        CancellationToken ct) => Run("export", StudioJson.Args(("what", what)), false, ct);

    [McpServerTool(Name = "get_memory", ReadOnly = true, OpenWorld = false)]
    [Description("Memory modules (chip maker, density, ranks, PMIC, temperature), EXPO / XMP profiles, and every adjustable setting with its live value, BIOS value and target. The chip revision (A-die or M-die) cannot be read; ask the user. dram_high_voltage = limited means the BIOS reports a 1.43 V DRAM limit.")]
    public Task<CallToolResult> GetMemory(CancellationToken ct) => Run("get_memory", null, true, ct);

    [McpServerTool(Name = "list_memory_presets", ReadOnly = true, OpenWorld = false)]
    [Description("Memory presets that come with the program or were saved by the user, with data rate, CL and voltages in mV. needs_high_voltage = true means DRAM voltage above 1.43 V.")]
    public Task<CallToolResult> ListMemoryPresets(CancellationToken ct) => Run("list_memory_presets", null, true, ct);

    [McpServerTool(Name = "fill_memory", Destructive = false, OpenWorld = false)]
    [Description("Fills targets on the Memory OC page. Only the user can write them to BIOS. Each fill starts from BIOS settings. Check changes, adjusted and not_filled. A rejected fill leaves previous targets in place. On a desktop, profile also fills CPU VDDIO with 1.40 V. needs_cpu_vddio = true means a desktop would boot at the default CPU VDDIO of 1.10 V and most likely fail: fill again with Set APU VDDIO in values, 1.40 V by default and 1.50 V at most, before the user writes.")]
    public async Task<CallToolResult> FillMemory(
        [Description("EXPO / XMP profile number from get_memory. Give only one of profile, preset and file")] int? profile = null,
        [Description("Preset name from list_memory_presets")] string? preset = null,
        [Description("Full path of a memory config file (.json) of this program or of memoryOC")] string? file = null,
        [Description("Single values, alone or on top of profile, preset or file. DRAM VDD / VDDQ at most 1.43 V")] MemValue[]? values = null,
        [Description("true only after the user accepted DRAM voltage above 1.43 V: from a preset on a board that reports high voltage as limited, or from a file")] bool? confirm_high_voltage = null,
        CancellationToken ct = default)
    {
        string? config = null;
        if (file != null)
        {
            try { config = await ReadConfigAsync(file, ct); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or ArgumentException or NotSupportedException)
            {
                return Text($"invalid_params: {file} cannot be read as a memory config file: {e.Message}", true);
            }
        }
        return await Run("fill_memory", StudioJson.Args(("profile", profile), ("preset", preset), ("config", config), ("values", values), ("confirm_high_voltage", confirm_high_voltage)), false, ct);
    }

    private const int MaxConfigBytes = 48 * 1024;   // The program takes requests up to 64 KiB.

    /// <summary>Read here, with the user's own rights, because the program runs elevated. Whitespace is dropped.</summary>
    private static async Task<string> ReadConfigAsync(string file, CancellationToken ct)
    {
        if (!Path.IsPathFullyQualified(file) || !file.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("Give the full path of a .json file.");
        if (new FileInfo(file).Length > 1024 * 1024) throw new ArgumentException("The file is too large.");
        using var doc = JsonDocument.Parse(await File.ReadAllTextAsync(file, ct));
        string text = Encoding.UTF8.GetString(StudioJson.Write(doc.RootElement.WriteTo));
        if (StudioJson.Write(w => w.WriteStringValue(text)).Length > MaxConfigBytes) throw new ArgumentException("The file is too large.");
        return text;
    }
}
