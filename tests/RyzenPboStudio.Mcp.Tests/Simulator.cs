using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

/// <summary>Stand-in for AMD Ryzen PBO Studio: an 8-core Ryzen 9000 with invented values and no hardware access. It speaks
/// protocol 1 and applies the program's main limits, so tools and skill can be tried without risk.</summary>
internal sealed class Simulator(string pipeName) : IAsyncDisposable
{
    private const int Cores = 8, MaxDecrease = 5;
    private static readonly string[] Bands = ["min", "low", "med", "high", "max"], Temps = ["low", "med", "high"];

    private readonly CancellationTokenSource _stop = new();
    private Task _listener = Task.CompletedTask;
    private readonly int[] _co = new int[Cores];
    private readonly int[] _unstableBelow = [-28, -22, -30, -18, -25, -30, -20, -27];   // A core fails its test below this CO.
    private readonly Dictionary<string, int> _pbo = new() { ["fmax"] = 5750, ["ppt"] = 88, ["edc"] = 150, ["tdc"] = 75, ["scalar"] = 1 };
    private readonly Dictionary<string, int> _ceiling = new() { ["fmax"] = 5750, ["ppt"] = 162, ["edc"] = 180, ["tdc"] = 120, ["scalar"] = 1 };
    private readonly int[] _cs = new int[15];
    private readonly List<string> _log = ["Simulator started"];
    private long _droppedLines;
    private readonly List<(string Id, string Kind, JsonObject Data, int[]? Initial)> _reports = [];
    private JsonObject? _test;
    private JsonArray? _testSteps;
    private int[] _testCores = [];
    private readonly Dictionary<string, string> _memory = new() { ["Set Mem Clock"] = "DDR5-4800", ["Set Tcl"] = "40", ["Set VDDIO"] = "1.100", ["Set DIMM VDDQ"] = "1.100", ["Set APU VDDIO"] = "1.100" };
    private readonly Dictionary<string, string> _memoryTargets = [];
    private int _limit;           // CCD0 limit in MHz, 0 for none.
    private readonly Stopwatch _testTime = new();
    private int _reportId;
    private int[]? _savedCo;
    private JsonObject? _savedPbo;
    private JsonArray? _savedCs;
    private bool _startPbo, _startLimit;

    public bool Enabled { get; set; } = true;
    public int Protocol { get; set; } = 1;
    public int? TestSeconds { get; set; }   // null keeps a test running until the harness sets this to 0 or stops it.
    public string? DropBeforeReply { get; set; }   // Method whose request is carried out but never answered.
    public string? WrongReplyId { get; set; }
    public bool EstimateEdc { get; init; } // Exercise Vermeer outputs without changing the default Ryzen 9000 fixture.
    public Dictionary<string, string> PboReadErrors { get; } = [];
    public Dictionary<string, string> PboWriteErrors { get; } = [];
    public List<string> Received { get; } = [];
    public int[] Co => _co;

    public void Start() => _listener = Task.Run(async () =>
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

    public async ValueTask DisposeAsync()
    {
        _stop.Cancel();
        await _listener;   // Release the pipe before a new simulator binds the same name.
        _stop.Dispose();
    }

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
            if (method == WrongReplyId)
            {
                WrongReplyId = null;
                reply["id"] = -1;
            }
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
        // Settle the previous run before another request can change the values it tested.
        if (_test != null && TestSeconds is int seconds && _testTime.Elapsed.TotalSeconds >= seconds)
        {
            FinishTest(_test);
            _test = null;
        }
        bool write = method is "apply_co" or "apply_pbo" or "apply_cs" or "start_test" or "start_measure" or "start_align" or "start_htfmax" or "limit_ccd" or "save_profile" or "load_profile" or "set_startup" or "set_options" or "fill_memory";
        if (write && _test != null) throw new Refusal("busy", "Not started: a stress test is running.");
        return method switch
        {
            "hello" => (int)p["protocol"]! == Protocol
                ? new JsonObject { ["protocol"] = Protocol, ["app_version"] = "V0.0.0-sim" }
                : throw new Refusal("protocol_mismatch", $"The program speaks protocol {Protocol}, the client {p["protocol"]}. Update the MCP server."),
            "get_status" => new JsonObject
            {
                ["app_version"] = "V0.0.0-sim", ["lang"] = "zh-Hans", ["lang_file"] = @"C:\sim 中文\lang\zh-Hans.ini",
                ["labels"] = new JsonObject
                {
                    ["Write to BIOS"] = "写入 BIOS", ["Core stats"] = "核心统计", ["Core errors"] = "本核报错",
                    ["Group steps"] = "随组回退", ["CO history"] = "CO 回退轨迹", ["Chart"] = "图表",
                    ["Comparison"] = "对齐图表", ["Result table"] = "结果表格",
                },
                ["blocked_by"] = _test != null ? "a stress test is running" : null,
                ["cpu"] = new JsonObject { ["name"] = "Simulated Ryzen 7 9700X", ["laptop"] = false, ["stock_fmax_mhz"] = 5550, ["ccds"] = 1, ["cores"] = List(Cores, i => new JsonObject { ["core"] = i, ["ccd"] = 0, ["enabled"] = true }) },
                ["running"] = _test != null ? new JsonObject { ["id"] = _test["id"]!.DeepClone(), ["kind"] = "test", ["source"] = "ai" } : null,
                ["last_id"] = _reports.LastOrDefault().Id, ["interrupted_test"] = null, ["handed_over_test"] = null, ["co_backoff_step"] = _step, ["startup"] = Startup(), ["options"] = _options.DeepClone(),
            },
            "get_monitor" => new JsonObject
            {
                ["age_seconds"] = 0.4, ["stale"] = false, ["data"] = new JsonObject
                {
                    ["tctl_c"] = 61.5, ["ppt_w"] = 88, ["fmax_mhz"] = _pbo["fmax"], ["bclk_mhz"] = 100.0,
                    ["ppt_limit_w"] = _pbo["ppt"], ["tdc_limit_a"] = _pbo["tdc"], ["edc_limit_a"] = _pbo["edc"],
                    ["edc_a"] = EstimateEdc ? 23.3 : 45.5, ["edc_raw_a"] = EstimateEdc ? 104.0 : 45.5, ["edc_estimated"] = EstimateEdc,
                    ["htf_limited"] = false, ["htf_cap_mhz"] = null,
                },
            },
            "get_tuning" => Tuning(),
            "get_log" => ReadLog((long?)p["after"], (int?)p["limit"]),
            "get_test_result" => Result((string?)p["id"]),
            "start_test" => StartTest(p),
            "stop_test" => StopTest(),
            "start_measure" => Measure(),
            "start_htfmax" => Htfmax(),
            "save_profile" or "load_profile" => Profile(p, method == "save_profile"),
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
    private JsonObject Pbo(bool ceiling = false)
    {
        var readings = new JsonObject();
        foreach (var (name, value) in ceiling ? _ceiling : _pbo)
        {
            string? error = PboReadErrors.GetValueOrDefault(name);
            readings[name] = error == null || ceiling && error != "unsupported" ? value : null;
        }
        return readings;
    }
    private JsonObject PboStatus() => new(_pbo.Keys.Select(name =>
        KeyValuePair.Create(name, (JsonNode?)(PboReadErrors.GetValueOrDefault(name) ?? "ok"))));
    private JsonArray CoList() => List(Cores, i => _co[i]);
    private JsonArray CsCells() => List(_cs.Length, i => new JsonObject { ["band"] = Bands[i / 3], ["temp"] = Temps[i % 3], ["value"] = _cs[i] });

    private JsonNode Tuning() => new JsonObject
    {
        ["co"] = List(Cores, i => new JsonObject { ["core"] = i, ["co"] = _co[i], ["enabled"] = true }),
        ["pbo"] = Pbo(), ["pbo_status"] = PboStatus(),
        ["ccd_limits"] = new JsonArray(new JsonObject { ["ccd"] = 0, ["limited"] = _limit > 0, ["set_by"] = _limit > 0 ? "ai" : null, ["mhz"] = _limit > 0 ? _limit : null, ["cores"] = _limitCores?.DeepClone() }),
        ["curve_shaper"] = new JsonObject { ["supported"] = true, ["readable"] = true, ["cells"] = CsCells() },
        ["limits"] = new JsonObject { ["co_min"] = -50, ["co_max"] = 30, ["max_decrease_per_write"] = MaxDecrease, ["pbo_ceiling"] = Pbo(ceiling: true) },
    };

    private JsonObject ReadLog(long? after, int? limit)
    {
        int take = Math.Clamp(limit ?? 100, 1, 500);
        long last = _droppedLines + _log.Count;
        long start = Math.Clamp(after ?? last - take, _droppedLines, last);
        int count = (int)Math.Min(take, last - start);
        return new JsonObject
        {
            ["lines"] = List(count, i => new JsonObject { ["seq"] = start + i + 1, ["text"] = _log[(int)(start - _droppedLines) + i] }),
            ["next_after"] = count > 0 ? start + count : after ?? last,
            ["last_seq"] = last,
            ["missed"] = after is long a ? Math.Max(0, _droppedLines - Math.Max(0, a)) : 0,
        };
    }

    private JsonObject NewReport(string kind)
    {
        string id = $"{kind}-sim-{++_reportId}";
        var data = new JsonObject { ["id"] = id, ["source"] = "ai", ["outcome"] = kind == "test" ? "running" : "done" };
        if (kind == "test") data["started_at"] = DateTime.Now;
        else data["alignment_chart"] = null;
        _reports.Add((id, kind, data, kind == "test" ? [.. _co] : null));
        if (_reports.Count > 10) _reports.RemoveAt(0);
        return data;
    }

    private JsonNode Result(string? id)
    {
        var report = id == null ? _reports.LastOrDefault() : _reports.FirstOrDefault(r => r.Id == id);
        if (report.Data == null) throw new Refusal("not_found", id == null ? "No test or measurement has run since the program started." : $"No result with id \"{id}\".");
        var data = report.Data.DeepClone().AsObject();
        if (report.Initial != null) data["core_stats"] = CoreStats(data, report.Initial);
        return new JsonObject { ["kind"] = report.Kind, [report.Kind == "test" ? "test" : "measurement"] = data };
    }

    private static JsonObject RankedCore(int core) => new()
    {
        ["core"] = core, ["rank"] = core + 1, ["rank_label"] = core < 2 ? "#1" : $"#{core + 1}",
        ["medal"] = core == 0 ? "gold" : core == 1 ? "silver" : null,
    };

    private static JsonObject CoreStats(JsonObject test, int[] initial)
    {
        var events = test["events"]!.AsArray();
        DateTime start = (DateTime)test["started_at"]!;
        var rows = List(Cores, i =>
        {
            var row = RankedCore(i);
            row["ccd"] = 0;
            row["in_scope"] = test["scope_cores"] == null || test["scope_cores"]!.AsArray().Any(c => (int)c! == i);
            row["initial_co"] = initial[i];
            row["current_co"] = test["co"]![i]!.DeepClone();
            int errors = 0, group = 0, total = 0;
            DateTime? last = null;
            var steps = new JsonArray();
            foreach (var entry in events)
            {
                string kind = (string)entry!["kind"]!;
                if (kind == "core_error" && entry["cores"]!.AsArray().Any(c => (int)c! == i))
                {
                    errors++;
                    last = (DateTime)entry["time"]!;
                }
                foreach (var change in entry["co_changes"]!.AsArray())
                {
                    if ((int)change!["core"]! != i) continue;
                    int from = (int)change["from"]!, to = (int)change["to"]!;
                    if (to <= from) continue;
                    total += to - from;
                    if (kind is "crash" or "crash_recovery") group++;
                    steps.Add(new JsonObject
                    {
                        ["time"] = entry["time"]!.DeepClone(), ["test"] = entry["test"]!.DeepClone(),
                        ["round"] = kind == "crash_recovery" ? 0 : 1, ["kind"] = kind, ["from"] = from, ["to"] = to,
                    });
                }
            }
            row["errors"] = errors;
            row["group_backoffs"] = group;
            row["total_backoff"] = total;
            row["last_error"] = last;
            row["steps"] = steps;
            return row;
        });
        return new JsonObject
        {
            ["started_at"] = start, ["elapsed_seconds"] = Math.Max(0, (long)(((DateTime?)test["finished_at"] ?? DateTime.Now) - start).TotalSeconds),
            ["passed_rounds"] = (string)test["outcome"]! == "passed" ? (int)test["rounds"]! : 0,
            ["named_errors"] = rows.Sum(r => (int)r!["errors"]!), ["unlocated_crashes"] = events.Count(e => (string)e!["kind"]! == "crash"),
            ["cores"] = rows,
        };
    }

    private JsonNode StartTest(JsonObject p)
    {
        string scope = ((string?)p["scope"] ?? "all").ToUpperInvariant();
        var cores = p["cores"]?.AsArray().Select(c => (int)c!).Order().ToArray();
        if (scope is not ("ALL" or "CUSTOM") || (scope == "CUSTOM") != (cores != null))
            throw new Refusal("invalid_params", "Use scope all or scope custom with cores on a single CCD.");
        if (cores != null && (cores.Length == 0 || cores.Any(c => c is < 0 or >= Cores) || cores.Distinct().Count() != cores.Length))
            throw new Refusal("invalid_params", "List one or more distinct physical cores.");
        _testCores = cores ?? Enumerable.Range(0, Cores).ToArray();
        _testTime.Restart();
        _test = NewReport("test");
        _test["mode"] = p["mode"]?.DeepClone();
        _testSteps = p["steps"] is JsonArray { Count: > 0 } steps ? steps : null;
        var first = _testSteps?[0];
        _test["current_test"] = (first?["test"] ?? p["mode"])!.DeepClone();
        _test["round"] = 1;
        _test["rounds"] = (int?)(first?["rounds"] ?? p["rounds"]) ?? 1;
        _test["co"] = CoList();
        _test["scope"] = scope;
        _test["scope_cores"] = cores == null ? null : List(cores.Length, i => cores[i]);
        _test["events"] = new JsonArray();
        _test["auto"] = p["auto_adjust"]?.DeepClone() ?? true;
        _log.Add($"AI started a test: {p["mode"]}");
        if (_log.Count > 2000)
        {
            _log.RemoveAt(0);
            _droppedLines++;
        }
        return new JsonObject { ["id"] = _test["id"]!.DeepClone() };
    }

    private JsonNode StopTest()
    {
        if (_test == null) throw new Refusal("not_running", "No test or measurement is running.");
        _test["outcome"] = "stopped";
        _test["finished_at"] = DateTime.Now;
        var id = _test["id"]!.DeepClone();
        _test = null;
        return new JsonObject { ["id"] = id };
    }

    /// <summary>Finishes at once, 12 below the start but never below what a core can hold.</summary>
    private JsonNode Align(int start)
    {
        if (start is < -30 or > 30) throw new Refusal("out_of_range", $"start_co {start} is outside -30 to 30.");
        for (int i = 0; i < Cores; i++) _co[i] = Math.Max(start - 12, _unstableBelow[i]);
        _alignedCo = [.. _co];
        _alignedCo[5] += 3;
        var report = NewReport("align");
        report["co"] = CoList();
        report["cores"] = AlignRows();
        report["alignment_chart"] = AlignmentChart(start, report["cores"]!.AsArray());
        return new JsonObject { ["id"] = report["id"]!.DeepClone(), ["max_seconds"] = 640 };
    }

    private JsonNode Measure()
    {
        var report = NewReport("measure");
        report["cores"] = AlignRows();
        return new JsonObject { ["id"] = report["id"]!.DeepClone(), ["estimated_seconds"] = Cores * 4 };
    }

    private int[] _alignedCo = new int[Cores];

    /// <summary>Core 0 is the reference; the alignment lowers core 5 three counts too far, 5 mV per count.</summary>
    private JsonArray AlignRows() => List(Cores, i =>
    {
        int mv = 5 * ((_co[i] - _alignedCo[i]) - (_co[0] - _alignedCo[0]));
        return new JsonObject
        {
            ["core"] = i, ["ccd"] = 0, ["freq_mhz"] = _pbo["fmax"], ["errors"] = 0, ["valid"] = true,
            ["align_state"] = i == 0 ? "reference" : mv > 5 ? "high" : mv < -5 ? "low" : "aligned", ["align_delta_mv"] = mv,
        };
    });

    private JsonObject AlignmentChart(int start, JsonArray measured)
    {
        const int tolerance = 5;
        // All simulated pairs are valid. Use a 0.4 mV/MHz slope for the baseline voltages.
        var rows = List(Cores, i =>
        {
            var row = RankedCore(i);
            int after = (int)measured[i]!["freq_mhz"]!, gain = 5 * Math.Max(0, start - _co[i]);
            int mv = (int)measured[i]!["align_delta_mv"]!;
            bool aligned = i != 0 && Math.Abs(mv) <= tolerance;
            row["co"] = _co[i];
            row["reference"] = i == 0;
            row["stopped"] = false;
            row["aligned"] = aligned;
            row["status"] = i == 0 ? "reference" : aligned ? "aligned" : mv < 0 ? "below_target" : "above_target";
            row["before_mhz"] = after - gain;
            row["after_mhz"] = after;
            row["gain_mhz"] = gain;
            row["before_v"] = Math.Round(1.2 + 0.005 * (start - _alignedCo[i]) - 0.0004 * gain, 3);
            row["after_v"] = Math.Round(1.2 + 0.005 * (_co[i] - _alignedCo[i]), 3);
            row["before_mv"] = i == 0 ? null : 5 * (_alignedCo[0] - _alignedCo[i]);
            row["after_mv"] = i == 0 ? null : mv;
            row["note"] = i == 0 ? "参考核心" : aligned ? "已对齐" : mv < 0 ? "低于目标" : "高于目标";
            return row;
        });
        var page = new JsonObject
        {
            ["ccd"] = 0, ["reference_core"] = 0, ["aligned"] = rows.Count(r => (bool)r!["aligned"]!),
            ["non_reference_cores"] = rows.Count - 1,
            ["peak_before_mhz"] = rows.Max(r => (int)r!["before_mhz"]!), ["peak_after_mhz"] = rows.Max(r => (int)r!["after_mhz"]!),
            ["mean_gain_mhz"] = rows.Average(r => (int)r!["gain_mhz"]!),
            ["mean_abs_before_mv"] = rows.Skip(1).Average(r => Math.Abs((int)r!["before_mv"]!)),
            ["mean_abs_after_mv"] = rows.Skip(1).Average(r => Math.Abs((int)r!["after_mv"]!)), ["cores"] = rows,
        };
        return new JsonObject { ["start_co"] = start, ["tolerance_mv"] = tolerance, ["ccds"] = new JsonArray(page) };
    }

    private JsonNode Htfmax()
    {
        var report = NewReport("htfmax");
        report["htfmax"] = new JsonObject { ["onset_c"] = 72, ["fmax_mhz"] = _pbo["fmax"], ["max_temp_c"] = 88.0, ["points"] = new JsonArray(new JsonObject { ["temp_c"] = 72, ["freq_limit_mhz"] = 5725, ["htfmax_mhz"] = 5725, ["onset"] = true }) };
        return new JsonObject { ["id"] = report["id"]!.DeepClone(), ["max_seconds"] = 360 };
    }

    private JsonNode Profile(JsonObject p, bool save)
    {
        bool co = (bool?)p["co"] == true, pbo = (bool?)p["pbo"] == true, cs = (bool?)p["cs"] == true;
        if (!co && !pbo && !cs) throw new Refusal("invalid_params", "Set at least one of co, pbo and cs to true.");
        if (save && pbo)
        {
            var limits = Pbo();
            limits.Remove("scalar");
            if (limits.Any(x => x.Value == null && PboReadErrors[x.Key] != "unsupported"))
                throw new Refusal("read_failed", "A supported PBO limit could not be read. Nothing was saved.");
            if (limits.All(x => x.Value == null)) throw new Refusal("unsupported", "No PBO limits can be saved.");
            _savedPbo = limits;
        }
        if (save && co) _savedCo = [.. _co];
        if (save && cs) _savedCs = CsCells();
        return Saved();
    }

    private JsonNode Saved() => new JsonObject
    {
        ["co"] = _savedCo is { } co ? List(Cores, i => co[i]) : null, ["pbo"] = _savedPbo?.DeepClone(), ["curve_shaper"] = _savedCs?.DeepClone(),
    };

    private JsonObject Startup() => new() { ["apply_pbo"] = _startPbo, ["limit_ccds"] = _startLimit };

    private JsonNode SetStartup(JsonObject p)
    {
        if (p.Count == 0) throw new Refusal("invalid_params", "Give apply_pbo or limit_ccds.");
        if ((bool?)p["limit_ccds"] == true && _limit == 0) throw new Refusal("not_saved", "No CCD limit is in effect.");
        if (p["apply_pbo"] is { } pbo)
        {
            if ((bool)pbo && _savedCo == null) throw new Refusal("not_saved", "There is no saved CO profile for this CPU.");
            _startPbo = (bool)pbo;
        }
        if (p["limit_ccds"] is { } limit) _startLimit = (bool)limit;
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

    /// <summary>Single cores are limited below a CCD that otherwise runs at Fmax.</summary>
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
        int sources = new[] { "profile", "preset", "config" }.Count(p.ContainsKey);
        if (sources > 1 || (sources == 0 && p["values"]?.AsArray() is not { Count: > 0 }))
            throw new Refusal("invalid_params", "Provide one source or individual values.");
        var target = new Dictionary<string, string>();
        void Fill(int rate, int cl, string volts) => (target["Set Mem Clock"], target["Set Tcl"], target["Set VDDIO"]) = ($"DDR5-{rate}", $"{cl}", volts);
        if (p["config"] is { } config)
        {
            if (JsonNode.Parse((string)config!) is not JsonObject obj || obj["format"] == null) throw new Refusal("invalid_params", "Not a recognized memory config file.");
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
        bool needsVddio = !target.ContainsKey("Set APU VDDIO") && target.Keys.Any(k => k is "Set Mem Clock" or "Set VDDIO" or "Set DIMM VDDQ");
        return new JsonObject { ["written_to_bios"] = false, ["changes"] = new JsonArray(target.Select(t => (JsonNode)new JsonObject { ["function"] = t.Key, ["bios"] = _memory[t.Key], ["target"] = t.Value }).ToArray()), ["not_filled"] = new JsonArray(), ["adjusted"] = new JsonArray(), ["needs_cpu_vddio"] = needsVddio, ["expert_mode"] = false };
    }

    // Test-only injection. All simulated failures occur in the first round.
    public void SimulateCrash(bool recovery = false) => AddTestEvent(_test!, null, recovery);

    private void AddTestEvent(JsonObject test, int? core, bool recovery = false)
    {
        var time = DateTime.Now;
        var changes = new JsonArray();
        if ((bool)test["auto"]!)
        {
            foreach (int i in core.HasValue ? [core.Value] : _testCores)
            {
                int from = _co[i];
                if (from == 30) continue;
                _co[i] = Math.Min(30, from + _step);
                changes.Add(new JsonObject { ["core"] = i, ["from"] = from, ["to"] = _co[i] });
            }
        }
        test["events"]!.AsArray().Add(new JsonObject
        {
            ["time"] = time, ["kind"] = core.HasValue ? "core_error" : recovery ? "crash_recovery" : "crash",
            ["test"] = test["current_test"]!.DeepClone(), ["cores"] = core.HasValue ? new JsonArray(core.Value) : new JsonArray(),
            ["co_changes"] = changes,
        });
        test["co"] = CoList();
    }

    private void FinishTest(JsonObject test)
    {
        bool auto = (bool)test["auto"]!;
        test["outcome"] = "passed";
        foreach (int i in _testCores)
        {
            if (_co[i] >= _unstableBelow[i]) continue;
            do AddTestEvent(test, i); while (auto && _co[i] < _unstableBelow[i]);
            if (!auto) { test["outcome"] = "core_error"; break; }
        }
        bool passed = (string)test["outcome"]! == "passed";
        if (passed)
        {
            if (_testSteps?.Last() is { } last)
            {
                test["current_test"] = last["test"]!.DeepClone();
                test["rounds"] = (int?)last["rounds"] ?? 1;
            }
            test["round"] = test["rounds"]!.DeepClone();
        }
        test["finished_at"] = DateTime.Now;
        test["stats"] = List(passed ? _testSteps?.Count ?? 1 : 1, step => new JsonObject
        {
            ["test"] = (_testSteps?[step]?["test"] ?? test["mode"])?.DeepClone(), ["cores"] = test["scope_cores"]?.DeepClone(), ["samples"] = 200, ["seconds"] = 100,
            ["core_freq"] = List(_testCores.Length, i => new JsonObject { ["core"] = _testCores[i], ["avg_mhz"] = _pbo["fmax"] - 100 - 5 * (_co[_testCores[i]] + 20) }),
            ["target_mhz"] = _pbo["fmax"], ["avg_temp_c"] = 78.5, ["max_temp_c"] = 82.1, ["temp_limit_c"] = 95,
            ["avg_ppt_w"] = 140.2, ["max_ppt_w"] = 148, ["ppt_limit_w"] = _pbo["ppt"], ["max_tdc_a"] = 95, ["tdc_limit_a"] = _pbo["tdc"],
            ["max_edc_a"] = EstimateEdc ? 118.4 : 150, ["max_edc_raw_a"] = 150, ["max_edc_estimated"] = EstimateEdc,
            ["edc_limit_a"] = _pbo["edc"], ["htf_limited_percent"] = null,
        });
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
        if (p.Count == 0) throw new Refusal("invalid_params", "Give at least one PBO limit.");
        foreach (var (name, value) in p)
        {
            if (PboReadErrors.TryGetValue(name, out string? error))
                throw new Refusal(error == "unsupported" ? error : "read_failed", $"{name} is unavailable.");
            if ((int)value! > _ceiling[name]) throw new Refusal("above_ceiling", $"{name} {value} is above {_ceiling[name]}, the highest value AI may write.");
        }
        bool written = false;
        var failed = new JsonArray();
        var verification = new JsonObject();
        foreach (var (name, value) in p)
        {
            int requested = (int)value!;
            string? command = null;
            if (_pbo[name] != requested)
            {
                written = true;
                string? error = PboWriteErrors.GetValueOrDefault(name);
                command = error == "command_failed" ? "FAILED" : "OK";
                if (error == "unavailable") PboReadErrors[name] = "read_failed";
                if (error is not ("command_failed" or "mismatch")) _pbo[name] = requested;
            }
            int? actual = PboReadErrors.ContainsKey(name) ? null : _pbo[name];
            string result = command == "FAILED" ? "command_failed" : actual == null ? "unavailable" :
                actual == requested ? "matched" : "mismatch";
            if (result != "matched") failed.Add(name);
            verification[name] = new JsonObject { ["requested"] = requested, ["actual"] = actual, ["command"] = command, ["result"] = result };
        }
        return new JsonObject
        {
            ["written"] = written, ["verified"] = failed.Count == 0, ["failed"] = failed,
            ["pbo"] = Pbo(), ["pbo_status"] = PboStatus(), ["verification"] = verification,
        };
    }

    private JsonNode ApplyCs(JsonObject p)
    {
        if (p["cells"] is not JsonArray { Count: > 0 } cells) throw new Refusal("invalid_params", "Give at least one cell.");
        var changes = new Dictionary<int, int>();
        foreach (var c in cells)
        {
            int band = Array.IndexOf(Bands, (string?)c?["band"]), temp = Array.IndexOf(Temps, (string?)c?["temp"]);
            if (band < 0 || temp < 0 || (int?)c?["value"] is not int value) throw new Refusal("invalid_params", "Invalid Curve Shaper cell.");
            int index = band * Temps.Length + temp;
            if (!changes.TryAdd(index, value)) throw new Refusal("invalid_params", "Duplicate Curve Shaper cell.");
            if (value is < -50 or > 30) throw new Refusal("out_of_range", "Curve Shaper value outside -50 to 30.");
            if (value < _cs[index] - MaxDecrease) throw new Refusal("step_too_large", "Curve Shaper decrease too large.");
        }
        foreach (var (index, value) in changes) _cs[index] = value;
        return new JsonObject { ["written"] = true, ["verified"] = true, ["cells"] = CsCells() };
    }
}
