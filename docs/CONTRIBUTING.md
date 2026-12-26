# Contributing

**English** | [简体中文](zh-CN/CONTRIBUTING.md)

Report bugs and suggest features in [Issues](https://github.com/lengmo23/RyzenPboStudio-MCP/issues). For problems with AMD Ryzen PBO Studio itself, use [its repository](https://github.com/lengmo23/RyzenPboStudio/issues).

## Repository layout

| Path | Content |
| --- | --- |
| `src/RyzenPboStudio.Mcp` | The MCP server |
| `skills` | The skills, installed separately into the agent |
| `tests/RyzenPboStudio.Mcp.Tests` | Automated tests and the simulator |
| `scripts` | Packaging script |
| `docs` | Documentation |

Range checks and permissions belong in AMD Ryzen PBO Studio, not in the MCP server.

## Build and test

You need the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0). Packaging also needs the Visual Studio C++ build tools, because the server is compiled to a native EXE. Run the commands in the repository root. None of them access real hardware.

Run the automated tests against the simulator:

```powershell
dotnet run --project .\tests\RyzenPboStudio.Mcp.Tests
```

Try the server with an agent, using a simulated 8-core CPU. Close AMD Ryzen PBO Studio first:

```powershell
dotnet run --project .\tests\RyzenPboStudio.Mcp.Tests -- --serve
```

Build the release package in the `release` folder:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\pack-release.ps1
```

Test the packaged EXE:

```powershell
dotnet run --project .\tests\RyzenPboStudio.Mcp.Tests -- "$PWD\release\RyzenPboStudio-MCP\RyzenPboStudio.Mcp.exe"
```

## JSON types

A native EXE has no reflection-based JSON serializer. List every new type used in a tool parameter in `StudioJson.cs`, and test the packaged EXE as well as the source.

## Versions

The MCP server and the skills share the `<Version>` in `RyzenPboStudio.Mcp.csproj`. The release tag is the same version with a `v` in front.

| Change | Example |
| --- | --- |
| Skill text or bug fixes | `1.0.0` → `1.0.1` |
| New tools or workflows | `1.0.1` → `1.1.0` |
| A newer AMD Ryzen PBO Studio is required | `1.1.0` → `2.0.0` |

Changes to a tool should also update the [tool reference](tool-reference.md) and the README, in English and Chinese.

## Releases

1. Set the new `<Version>`, rewrite `.github/release-notes.md`, commit and push.
2. Build the package and test the packaged EXE as shown above.
3. Create a draft, check it on GitHub, then publish it:

   ```powershell
   $v = '1.0.0'
   gh release create "v$v" --draft --target main --title "Ryzen PBO Studio MCP $v" --notes-file .github\release-notes.md .\release\RyzenPboStudio-MCP_Windows_x86_64.zip ".\release\RyzenPboStudio-MCP_${v}_checksums.txt"
   ```

| Part | Format |
| --- | --- |
| Tag | `v1.0.0` |
| Title | `Ryzen PBO Studio MCP 1.0.0` |
| Package | `RyzenPboStudio-MCP_Windows_x86_64.zip`, always the same name so the download links keep working |
| Checksum | `RyzenPboStudio-MCP_1.0.0_checksums.txt` (SHA-256) |
| Notes | **Highlights**, **What's Changed** with one line per change, and **Full Changelog** with a link such as `compare/v1.0.0...v1.0.1` |
