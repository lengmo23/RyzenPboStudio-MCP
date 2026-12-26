using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

/// <summary>Stand-in for AMD Ryzen PBO Studio: an 8-core Ryzen 9000 with invented values and no hardware access. It speaks
/// protocol 1 and applies the program's main limits, so tools and skill can be tried without risk.</summary>
internal sealed class Simulator(string pipeName) : IDisposable
{
    private const int Cores = 8, MaxDecrease = 5;
    private static readonly string[] Bands = ["min", "low", "med", "high", "max"], Temps = ["low", "med", "high"];

    private readonly CancellationTokenSource _stop = new();
    private readonly int[] _co = new int[Cores];
    private readonly int[] _unstableBelow = [-28, -22, -30, -18, -25, -30, -20, -27];   // A core fails its test below this CO.
    private readonly Dictionary<string, int> _pbo = new() { ["fmax"] = 5750, ["ppt"] = 88, ["edc"] = 150, ["tdc"] = 75, ["scalar"] = 1 };
    private readonly Dictionary<string, int> _ceiling = new() { ["fmax"] = 5750, ["ppt"] = 162, ["edc"] = 180, ["tdc"] = 120, ["scalar"] = 1 };
    private readonly int[] _cs = new int[15];
    private readonly List<string> _log = ["Simulator started"];
    private JsonObject? _test;
    private JsonObject? _align;   // Latest run when it was an alignment.
    private readonly Dictionary<string, string> _memory = new() { ["Set Mem Clock"] = "DDR5-4800", ["Set Tcl"] = "40", ["Set VDDIO"] = "1.100", ["Set APU VDDIO"] = "1.100" };
    private readonly Dictionary<string, string> _memoryTargets = [];
    private int _limit;           // CCD0 limit in MHz, 0 for none.
    private DateTime _testEnds;
    private int _tests;
    private int[]? _savedCo;
    private JsonObject? _savedPbo;
    private bool _startPbo, _startLimit;

    public bool Enabled { get; set; } = true;
    public int Protocol { get; set; } = 1;
    public double TestSeconds { get; set; } = 5;
    public string? DropBeforeReply { get; set; }   // Method whose request is carried out but never answered.
    public List<string> Received { get; } = [];
    public int[] Co => _co;

    public void Start() => _ = Task.Run(async () =>
    {
        try
        {
            while (true)
            {
                using var pipe = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                await pipe.WaitForConnectionAsync(_stop.Token);
                try { await ServeAsync(pipe); }
                catch (IOException) { }
            }
        }
        catch (OperationCanceledException) { }
    });

    public void Dispose() => _stop.Cancel();

    private sealed class Refusal(string code, string message) : Exception(message)
    {
        public string Code { get; } = code;
    }

    private async Task ServeAsync(Stream pipe)
    {
        var reader = new StreamReader(pipe, new UTF8Encoding(false));
        while (await reader.ReadLineAsync(_stop.Token) is { } line)
        {
            var request = JsonNode.Parse(line)!.AsObject();
            string method = (string)request["method"]!;
            JsonObject reply;
            lock (Received) Received.Add(line);
            try { reply = new() { ["ok"] = true, ["result"] = Run(method, request["params"]?.AsObject() ?? new JsonObject()) }; }
            catch (Refusal e) { reply = new() { ["ok"] = false, ["error"] = new JsonObject { ["code"] = e.Code, ["message"] = e.Message } }; }
            reply["id"] = request["id"]!.DeepClone();
            if (method == DropBeforeReply)
            {
                DropBeforeReply = null;
                return;
            }
            await pipe.WriteAsync(Encoding.UTF8.GetBytes(reply.ToJsonString(Relaxed) + "\n"), _stop.Token);
            if (reply["error"]?["code"]?.ToString() == "protocol_mismatch") return;
        }
    }

    // Like the program: Chinese text is sent as is.
    private static readonly JsonSerializerOptions Relaxed = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private JsonNode Run(string method, JsonObject p)
    {
        if (method != "hello" && !Enabled) throw new Refusal("not_allowed", "MCP control is off in the program. Only the user can turn it on, in Settings.");
        bool write = method is "apply_co" or "apply_pbo" or "apply_cs" or "start_align" or "start_htfmax" or "limit_ccd" or "save_profile" or "load_profile" or "set_startup" or "set_options" or "fill_memory";
        if (write && Running) throw new Refusal("busy", "Not started: a stress test is running.");
        return method switch
        {
            "hello" => (int)p["protocol"]! == Protocol
                ? new JsonObject { ["protocol"] = Protocol, ["app_version"] = "V0.0.0-sim" }
                : throw new Refusal("protocol_mismatch", $"The program speaks protocol {Protocol}, the client {p["protocol"]}. Update the MCP server."),
            "get_status" => new JsonObject
            {
                ["app_version"] = "V0.0.0-sim", ["lang"] = "zh-Hans", ["lang_file"] = @"C:\sim 中文\lang\zh-Hans.ini", ["labels"] = new JsonObject { ["Write to BIOS"] = "写入 BIOS" },
                ["blocked_by"] = Running ? "a stress test is running" : null,
                ["cpu"] = new JsonObject { ["name"] = "Simulated Ryzen 7 9700X", ["laptop"] = false, ["stock_fmax_mhz"] = 5550, ["ccds"] = 1, ["cores"] = List(Cores, i => new JsonObject { ["core"] = i, ["ccd"] = 0, ["enabled"] = true }) },
                ["running"] = Running ? new JsonObject { ["id"] = _test!["id"]!.DeepClone(), ["kind"] = "test", ["source"] = "ai" } : null,
                ["last_id"] = _test?["id"]?.DeepClone(), ["interrupted_test"] = null, ["handed_over_test"] = null, ["co_backoff_step"] = _step, ["startup"] = Startup(), ["options"] = _options.DeepClone(),
            },
            "get_monitor" => new JsonObject { ["age_seconds"] = 0.4, ["stale"] = false, ["data"] = new JsonObject { ["tctl_c"] = 61.5, ["ppt_w"] = 88, ["fmax_mhz"] = _pbo["fmax"], ["bclk_mhz"] = 100.0, ["htf_limited"] = false, ["htf_cap_mhz"] = null } },
            "get_tuning" => Tuning(),
            "get_log" => new JsonObject { ["lines"] = List(_log.Count, i => new JsonObject { ["seq"] = i + 1, ["text"] = _log[i] }), ["next_after"] = _log.Count, ["last_seq"] = _log.Count, ["missed"] = 0 },
            "get_test_result" => Result(),
            "start_test" => StartTest(p),
            "stop_test" => StopTest(),
            "start_measure" => Measure(),
            "start_htfmax" => Htfmax(),
            "save_profile" => SaveProfile(p),
            "load_profile" => Saved(),
            "set_startup" => SetStartup(p),
            "set_options" => SetOptions(p),
            "export" => (string?)p["what"] is "memory" or "spd" ? new JsonObject { ["path"] = $"C:\\sim\\{p["what"]}" } : throw new Refusal("invalid_params", "what must be memory or spd."),
            "apply_co" => ApplyCo(p),
            "apply_pbo" => ApplyPbo(p),
            "apply_cs" => ApplyCs(p),
            "start_align" => Align((int)p["start_co"]!),
            "limit_ccd" => LimitCcd((int)p["ccd"]!, (int)p["mhz"]!, p["cores"] as JsonArray),
            "get_memory" => Memory(),
            "list_memory_presets" => new JsonObject { ["presets"] = new JsonArray(MemoryPreset("Sim/6000-CL30", 6000, 30, 1400), MemoryPreset("Sim/6400-CL28", 6400, 28, 1500)) },
            "fill_memory" => FillMemory(p),
            _ => throw new Refusal("unknown_method", $"Unknown method \"{method}\"."),
        };
    }

    private static JsonArray List(int count, Func<int, JsonNode> item) => new(Enumerable.Range(0, count).Select(item).ToArray());
    private static JsonObject Pbo(Dictionary<string, int> values) => new(values.Select(v => KeyValuePair.Create(v.Key, (JsonNode?)v.Value)));
    private JsonArray CoList() => List(Cores, i => _co[i]);
    private bool Running => _test != null && (string)_test["outcome"]! == "running" && DateTime.Now < _testEnds;

    private JsonNode Tuning() => new JsonObject
    {
        ["co"] = List(Cores, i => new JsonObject { ["core"] = i, ["co"] = _co[i], ["enabled"] = true }),
        ["pbo"] = Pbo(_pbo),
        ["ccd_limits"] = new JsonArray(new JsonObject { ["ccd"] = 0, ["limited"] = _limit > 0, ["set_by"] = _limit > 0 ? "ai" : null, ["mhz"] = _limit > 0 ? _limit : null, ["cores"] = _limitCores?.DeepClone() }),
        ["curve_shaper"] = new JsonObject { ["supported"] = true, ["readable"] = true, ["cells"] = List(15, i => new JsonObject { ["band"] = Bands[i / 3], ["temp"] = Temps[i % 3], ["value"] = _cs[i] }) },
        ["limits"] = new JsonObject { ["co_min"] = -50, ["co_max"] = 30, ["max_decrease_per_write"] = MaxDecrease, ["pbo_ceiling"] = Pbo(_ceiling) },
    };

    private JsonNode StartTest(JsonObject p)
    {
        if (Running) throw new Refusal("busy", "Not started: a stress test is running.");
        _align = null;
        _testEnds = DateTime.Now.AddSeconds(TestSeconds);
        _test = new() { ["id"] = $"test-sim-{++_tests}", ["source"] = "ai", ["outcome"] = "running", ["mode"] = p["mode"]?.DeepClone(), ["events"] = new JsonArray(), ["auto"] = p["auto_adjust"]?.DeepClone() ?? true };
        _log.Add($"AI started a test: {p["mode"]}");
        return new JsonObject { ["id"] = _test["id"]!.DeepClone() };
    }

    private JsonNode StopTest()
    {
        if (!Running) throw new Refusal("not_running", "No test or measurement is running.");
        _test!["outcome"] = "stopped";
        return new JsonObject { ["id"] = _test["id"]!.DeepClone() };
    }

    /// <summary>Finishes at once, 12 below the start but never below what a core can hold.</summary>
    private JsonNode Align(int start)
    {
        if (start is < -30 or > 30) throw new Refusal("out_of_range", $"start_co {start} is outside -30 to 30.");
        for (int i = 0; i < Cores; i++) _co[i] = Math.Max(start - 12, _unstableBelow[i]);
        _alignedCo = [.. _co];
        _alignedCo[5] += 3;
        _align = new() { ["id"] = "align-sim", ["source"] = "ai", ["outcome"] = "done", ["co"] = CoList(), ["cores"] = AlignRows() };
        return new JsonObject { ["id"] = "align-sim", ["max_seconds"] = 640 };
    }

    private JsonNode Measure()
    {
        _align = new() { ["id"] = "measure-sim", ["source"] = "ai", ["outcome"] = "done", ["cores"] = AlignRows() };
        return new JsonObject { ["id"] = "measure-sim", ["estimated_seconds"] = Cores * 4 };
    }

    private int[] _alignedCo = new int[Cores];

    /// <summary>Core 0 is the reference; the alignment lowers core 5 three counts too far, 5 mV per count.</summary>
    private JsonArray AlignRows() => List(Cores, i =>
    {
        int mv = 5 * (_co[i] - _alignedCo[i]);
        return new JsonObject
        {
            ["core"] = i, ["ccd"] = 0, ["freq_mhz"] = _pbo["fmax"], ["errors"] = 0, ["valid"] = true,
            ["align_state"] = i == 0 ? "reference" : mv > 5 ? "high" : mv < -5 ? "low" : "aligned", ["align_delta_mv"] = mv,
        };
    });

    private JsonNode Htfmax()
    {
        _align = new()
        {
            ["id"] = "htfmax-sim", ["source"] = "ai", ["outcome"] = "done",
            ["htfmax"] = new JsonObject { ["onset_c"] = 72, ["fmax_mhz"] = _pbo["fmax"], ["max_temp_c"] = 88.0, ["points"] = new JsonArray(new JsonObject { ["temp_c"] = 72, ["freq_limit_mhz"] = 5725, ["htfmax_mhz"] = 5725, ["onset"] = true }) },
        };
        return new JsonObject { ["id"] = "htfmax-sim", ["max_seconds"] = 360 };
    }

    private JsonNode SaveProfile(JsonObject p)
    {
        if (p.Count == 0) throw new Refusal("invalid_params", "Set at least one of co, pbo and cs to true.");
        if (p.ContainsKey("co")) _savedCo = [.. _co];
        if (p.ContainsKey("pbo")) _savedPbo = Pbo(_pbo);
        return Saved();
    }

    private JsonNode Saved() => new JsonObject
    {
        ["co"] = _savedCo is { } co ? List(Cores, i => co[i]) : null, ["pbo"] = _savedPbo?.DeepClone(), ["curve_shaper"] = null,
    };

    private JsonObject Startup() => new() { ["apply_pbo"] = _startPbo, ["limit_ccds"] = _startLimit };

    private JsonNode SetStartup(JsonObject p)
    {
        if (p["apply_pbo"] is { } pbo)
        {
            if ((bool)pbo && _savedCo == null) throw new Refusal("not_saved", "There is no saved CO profile for this CPU.");
            _startPbo = (bool)pbo;
        }
        if (p["limit_ccds"] is { } limit)
        {
            if ((bool)limit && _limit == 0) throw new Refusal("not_saved", "No CCD limit is in effect.");
            _startLimit = (bool)limit;
        }
        var result = Startup();
        result["saved"] = Saved();
        return result;
    }

    private int _step = 2;
    private readonly JsonObject _options = new() { ["confirm_exit"] = false, ["close_to_tray"] = false, ["hide_at_startup"] = false, ["check_updates"] = true };
    private JsonArray? _limitCores;

    private JsonNode SetOptions(JsonObject p)
    {
        if (p.Count == 0) throw new Refusal("invalid_params", "Give at least one option.");
        foreach (var (key, value) in p)
        {
            if (key != "co_backoff_step") _options[key] = value!.DeepClone();
            else if ((int)value! is >= 1 and <= 5) _step = (int)value!;
            else throw new Refusal("out_of_range", "co_backoff_step must be 1 to 5.");
        }
        return new JsonObject { ["co_backoff_step"] = _step, ["options"] = _options.DeepClone() };
    }

    /// <summary>Single cores are limited below a CCD that otherwise runs at FMax.</summary>
    private JsonNode LimitCcd(int ccd, int mhz, JsonArray? cores)
    {
        if (ccd != 0) throw new Refusal("invalid_params", "ccd must be 0 to 0.");
        if (cores != null && mhz == 0) throw new Refusal("invalid_params", "mhz 0 undoes the limit of the whole CCD; omit cores.");
        var chosen = cores?.Select(c => (int)c!).ToHashSet();
        _limitCores = chosen == null ? null : List(Cores, i => new JsonObject { ["core"] = i, ["mhz"] = chosen.Contains(i) ? mhz : _pbo["fmax"] });
        _limit = chosen == null ? mhz : _pbo["fmax"];
        return new JsonObject { ["written"] = true, ["verified"] = true };
    }

    private JsonNode Memory() => new JsonObject
    {
        ["type"] = "DDR5", ["laptop"] = false, ["expert_mode"] = false, ["ready"] = true, ["modules_installed"] = 2,
        ["modules"] = List(2, _ => new JsonObject { ["maker"] = "Simulated", ["capacity_gb"] = 16, ["ranks"] = 1, ["chip_maker"] = "SK Hynix", ["chip_gbit"] = 16, ["temp_c"] = 41.5 }),
        ["profiles"] = new JsonArray(new JsonObject { ["profile"] = 1, ["kind"] = "EXPO", ["summary"] = "6000 MT/s  36-36-36-76  1.350 V", ["vdd_mv"] = 1350, ["vddq_mv"] = 1350 }),
        ["dram_high_voltage"] = "limited",
        ["settings"] = new JsonArray(_memory.Select(s => (JsonNode)new JsonObject
        {
            ["function"] = s.Key, ["live"] = s.Value, ["bios"] = s.Value, ["target"] = _memoryTargets.GetValueOrDefault(s.Key, s.Value), ["changed"] = _memoryTargets.ContainsKey(s.Key),
        }).ToArray()),
    };

    private static JsonObject MemoryPreset(string name, int rate, int cl, int mv) =>
        new() { ["name"] = name, ["ddr_rate"] = rate, ["cl"] = cl, ["vdd_mv"] = mv, ["vddq_mv"] = mv, ["needs_high_voltage"] = mv > 1430 };

    private JsonNode FillMemory(JsonObject p)
    {
        var target = new Dictionary<string, string>();
        void Fill(int rate, int cl, string volts) => (target["Set Mem Clock"], target["Set Tcl"], target["Set VDDIO"]) = ($"DDR5-{rate}", $"{cl}", volts);
        if (p["config"] is { } config)
        {
            if (JsonNode.Parse((string)config!)?["format"] == null) throw new Refusal("invalid_params", "Not a recognized memory config file.");
            Fill(6000, 30, "1.400");
        }
        else switch ((int?)p["profile"], (string?)p["preset"])
        {
            case (1, null): Fill(6000, 36, "1.350"); target["Set APU VDDIO"] = "1.400"; break;
            case (null, "Sim/6000-CL30"): Fill(6000, 30, "1.400"); target["Set APU VDDIO"] = "1.400"; break;
            case (null, "Sim/6400-CL28"):
                if (p["confirm_high_voltage"]?.GetValue<bool>() != true) throw new Refusal("voltage_unconfirmed", "DRAM voltage 1.500 V is above 1.43 V and the BIOS reports high voltage as limited.");
                Fill(6400, 28, "1.500");
                break;
            case (null, null): break;
            default: throw new Refusal("not_found", "No such profile or preset.");
        }
        foreach (var v in p["values"]?.AsArray() ?? [])
        {
            var (function, value) = ((string)v!["function"]!, (string)v["value"]!);
            if (!_memory.ContainsKey(function)) throw new Refusal("out_of_range", $"Nothing was filled in. {function}: not adjustable here");
            target[function] = value;
        }
        _memoryTargets.Clear();
        foreach (var (k, v) in target) _memoryTargets[k] = v;
        return new JsonObject { ["written_to_bios"] = false, ["changes"] = new JsonArray(target.Select(t => (JsonNode)new JsonObject { ["function"] = t.Key, ["bios"] = _memory[t.Key], ["target"] = t.Value }).ToArray()), ["not_filled"] = new JsonArray(), ["needs_cpu_vddio"] = target.ContainsKey("Set Mem Clock") && !target.ContainsKey("Set APU VDDIO"), ["expert_mode"] = false };
    }

    private JsonNode Result()
    {
        if (_align != null) return new JsonObject { ["kind"] = ((string)_align["id"]!).Split('-')[0], ["measurement"] = _align.DeepClone() };
        if (_test == null) throw new Refusal("not_found", "No test or measurement has run since the program started.");
        if ((string)_test["outcome"]! == "running" && !Running)
        {
            bool auto = (bool)_test["auto"]!;
            _test["outcome"] = "passed";
            for (int i = 0; i < Cores; i++)
            {
                if (_co[i] >= _unstableBelow[i]) continue;
                int from = _co[i];
                if (auto) while (_co[i] < _unstableBelow[i]) _co[i] += 2;
                else _test["outcome"] = "core_error";
                _test["events"]!.AsArray().Add(new JsonObject { ["kind"] = "core_error", ["cores"] = new JsonArray(i), ["co_changes"] = auto ? new JsonArray(new JsonObject { ["core"] = i, ["from"] = from, ["to"] = _co[i] }) : new JsonArray() });
            }
            _test["co"] = CoList();
            _test["stats"] = new JsonArray(new JsonObject
            {
                ["test"] = _test["mode"]?.DeepClone(), ["cores"] = null, ["samples"] = 200, ["seconds"] = 100,
                ["core_freq"] = List(Cores, i => new JsonObject { ["core"] = i, ["avg_mhz"] = _pbo["fmax"] - 100 - 5 * (_co[i] + 20) }),
                ["target_mhz"] = _pbo["fmax"], ["avg_temp_c"] = 78.5, ["max_temp_c"] = 82.1, ["temp_limit_c"] = 95,
                ["avg_ppt_w"] = 140.2, ["max_ppt_w"] = 148, ["ppt_limit_w"] = _pbo["ppt"], ["max_tdc_a"] = 95, ["tdc_limit_a"] = _pbo["tdc"],
                ["max_edc_a"] = 150, ["edc_limit_a"] = _pbo["edc"], ["htf_limited_percent"] = null,
            });
        }
        return new JsonObject { ["kind"] = "test", ["test"] = _test.DeepClone() };
    }

    private JsonNode ApplyCo(JsonObject p)
    {
        var changes = p["cores"]!.AsArray().Select(c => ((int)c!["core"]!, (int)c["co"]!)).ToList();
        foreach (var (core, co) in changes)
        {
            if (core is < 0 or >= Cores) throw new Refusal("invalid_params", $"Core {core} does not exist; cores are 0 to {Cores - 1}.");
            if (co is < -50 or > 30) throw new Refusal("out_of_range", $"Core {core}: CO {co} is outside -50 to 30.");
            if (co < _co[core] - MaxDecrease) throw new Refusal("step_too_large", $"Core {core}: CO {_co[core]} -> {co} lowers it by more than {MaxDecrease} in one write.");
        }
        foreach (var (core, co) in changes) _co[core] = co;
        return new JsonObject { ["written"] = true, ["verified"] = true, ["co"] = CoList() };
    }

    private JsonNode ApplyPbo(JsonObject p)
    {
        foreach (var (name, value) in p)
            if ((int)value! > _ceiling[name]) throw new Refusal("above_ceiling", $"{name} {value} is above {_ceiling[name]}, the highest value AI may write.");
        foreach (var (name, value) in p) _pbo[name] = (int)value!;
        return new JsonObject { ["written"] = true, ["verified"] = true, ["failed"] = new JsonArray(), ["pbo"] = Pbo(_pbo) };
    }

    private JsonNode ApplyCs(JsonObject p)
    {
        foreach (var c in p["cells"]!.AsArray())
            _cs[Array.IndexOf(Bands, (string)c!["band"]!) * 3 + Array.IndexOf(Temps, (string)c["temp"]!)] = (int)c["value"]!;
        return new JsonObject { ["written"] = true, ["verified"] = true };
    }
}
