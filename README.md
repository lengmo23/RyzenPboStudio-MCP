# RyzenPboStudio-MCP

[![Release](https://img.shields.io/github/v/release/lengmo23/RyzenPboStudio-MCP?label=Release&color=2f80ed)](https://github.com/lengmo23/RyzenPboStudio-MCP/releases/latest)
[![CI](https://github.com/lengmo23/RyzenPboStudio-MCP/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/lengmo23/RyzenPboStudio-MCP/actions/workflows/ci.yml)
![Windows 10 / 11 x64](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078D4)
[![License](https://img.shields.io/badge/License-GPL--3.0-A42E2B)](LICENSE)

**English** | [简体中文](README.zh-CN.md)

RyzenPboStudio-MCP lets your AI agent overclock AMD Ryzen processors and DDR5 memory. It is a [Model Context Protocol](https://modelcontextprotocol.io) (MCP) server for [AMD Ryzen PBO Studio](https://github.com/lengmo23/RyzenPboStudio), and it comes with skills that guide the agent through the whole process, so you can start without overclocking experience.

[Installation](docs/installation.md) | [Update](docs/installation.md#updating) | [Usage guide](docs/usage.md) | [Tool reference](docs/tool-reference.md) | [Troubleshooting](docs/troubleshooting.md) | [Contributing](docs/CONTRIBUTING.md)

## Key features

- **CPU tuning**: Set PBO limits, Curve Optimizer (CO) and Curve Shaper. Align core voltages and compare clocks and voltages before and after on each CCD.
- **Stability testing**: Follow each y-cruncher run by ID and see which cores reported errors and which had their CO raised as a group.
- **Memory tuning**: Read DDR5 modules, EXPO / XMP profiles and presets, and fill in target values for you to review.
- **Crash recovery**: Pick up again after a freeze or restart, using the notes the agent keeps.
- **Limits you control**: AMD Ryzen PBO Studio checks every write. Only you can write memory settings to the BIOS.

## Disclaimers

> [!WARNING]
> Unstable settings can cause crashes, restarts or data loss, and unsuitable memory settings can stop the PC from booting. Save your work before letting the agent test or write anything.
>
> **AI is not always right.** Its suggestions and conclusions are for reference only. Go by how stable your PC actually is in stress tests and everyday use. If you see errors, blue screens or restarts, go back to the last stable settings, and check every value yourself before writing memory settings to the BIOS.

Access is off by default. After you turn on **MCP control** in AMD Ryzen PBO Studio, the agent can use every tool without asking you each time. The switch stays on after a restart until you turn it off. See [Permissions and limits](#permissions-and-limits).

## Requirements

- Windows 10 / 11 x64
- A Ryzen 5000, 7000 or 9000 series processor. Memory tuning requires DDR5
- [AMD Ryzen PBO Studio](https://github.com/lengmo23/RyzenPboStudio/releases/latest) **4.1.0 or later**. Tray monitoring during tests and sleep recovery require 4.1.1 or later. Per-limit PBO readback checks, per-core error history and alignment comparisons require 4.1.2 or later.
- An AI agent that supports stdio MCP servers, such as Claude Code, Codex, Cursor, Gemini CLI or VS Code

CPU tuning is not available on platforms without PBO support, such as non-HX laptop processors and A620 / B840 motherboards that do not expose the SMU interface.

## Getting started

### Let your agent install it (recommended)

Copy this prompt into an agent that can run commands on your PC:

```text
Install RyzenPboStudio-MCP for me: https://github.com/lengmo23/RyzenPboStudio-MCP

1. Read docs/installation.md and follow "Manual installation". If this server is already installed, stop and show me the update instructions.
2. Download RyzenPboStudio-MCP_Windows_x86_64.zip and its checksum file from the same release. Verify SHA-256 before extracting. Install in a permanent folder. No separate .NET or Git installation is needed.
3. Add the MCP server to your own MCP configuration as ryzen-pbo-studio, available in all projects. Do not change any other settings.
4. Copy both folders in skills to your skills directory. If you cannot load SKILL.md files automatically, tell me where to find them.
5. Tell me where it is installed and remind me to restart you.

Only install it. Do not run tests or change any CPU or memory settings.
```

### Install it yourself

Follow the [installation guide](docs/installation.md). The standard MCP configuration is:

```json
{
  "mcpServers": {
    "ryzen-pbo-studio": {
      "command": "C:\\Users\\YOUR_NAME\\RyzenPboStudio-MCP\\RyzenPboStudio.Mcp.exe"
    }
  }
}
```

### Your first prompt

1. Open AMD Ryzen PBO Studio and turn on **Settings → MCP control**. You only need to do this once.
2. Restart your agent and enter:

   ```text
   Show me the current tuning status of my CPU.
   ```

Check that the reply shows your CPU model and the current settings. This prompt only reads data. You can also ask “Show me my memory settings.” When ready, try “Overclock my CPU” or “Overclock my memory”. See the [usage guide](docs/usage.md).

## Skills

| Skill | Use it to |
| --- | --- |
| [`ryzen-pbo-tuning`](skills/ryzen-pbo-tuning/SKILL.md) | Tune the CPU: PBO limits, voltage alignment, CO and stability tests |
| [`ryzen-memory-tuning`](skills/ryzen-memory-tuning/SKILL.md) | Tune DDR5 memory: EXPO, presets, PMIC voltage checks and verification |

The skills are written in English and tell the agent to reply in your language, using the button names shown in the app.

During CPU tuning, the agent checks each requested PBO limit against live readings. It reports the stability test result separately from whether temperatures met your targets.

## Tools

With Studio 4.1.2, `get_monitor` and `get_test_result` identify EDC estimates and preserve raw readings. The configured limit stays separate.

RyzenPboStudio-MCP 1.0.2 provides 22 tools. See the [tool reference](docs/tool-reference.md) for parameters and limits.

- **Status and results** (5 tools)
  - `get_status`, `get_monitor`, `get_tuning`, `get_log`, `get_test_result`
- **Tests and measurements** (5 tools)
  - `start_test`, `start_measure`, `start_align`, `start_htfmax`, `stop_test`
- **CPU tuning** (4 tools)
  - `apply_co`, `apply_pbo`, `apply_cs`, `limit_ccd`
- **Memory** (3 tools)
  - `get_memory`, `list_memory_presets`, `fill_memory`
- **Profiles and program settings** (5 tools)
  - `save_profile`, `load_profile`, `set_startup`, `set_options`, `export`

## Permissions and limits

```text
AI agent ⇄ RyzenPboStudio.Mcp.exe (stdio) ⇄ named pipe ⇄ AMD Ryzen PBO Studio ⇄ hardware
```

The MCP server only forwards requests. It never touches the hardware and does not need administrator rights. AMD Ryzen PBO Studio enforces these limits:

| Setting | What the agent can do |
| --- | --- |
| CO and Curve Shaper | Lower each value by at most 5 per write. Voltage alignment lowers CO step by step on its own, and can go much further |
| Desktop PPT / TDC / EDC | For each limit, use the higher of the initial value and the desktop recommendation of 162 W / 120 A / 180 A (one CCD) or 270 W / 210 A / 255 A (two CCDs) |
| Fmax, Scalar and laptop power and current limits | Stay at or below the initial values. The app reads them at startup or when you turn on MCP control. See `get_tuning` → `limits.pbo_ceiling` |
| Memory | Fill in target values. Only you can click **Write to BIOS** |
| MCP control and Expert mode | Nothing. Only you can switch them |

## Contributing

Bug reports and suggestions are welcome in [Issues](https://github.com/lengmo23/RyzenPboStudio-MCP/issues). To build from source, or try the server without real hardware, see [Contributing](docs/CONTRIBUTING.md).

## License

[GPL-3.0](LICENSE). The release package also contains the [MCP C# SDK](https://github.com/modelcontextprotocol/csharp-sdk) (Apache-2.0) and parts of .NET (MIT). See [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
