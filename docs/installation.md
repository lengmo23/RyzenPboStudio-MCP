# Installation

**English** | [简体中文](zh-CN/installation.md)

- [Manual installation](#manual-installation)
- [Client configuration](#client-configuration)
- [Updating](#updating)

To let your agent do the work, use the prompt in the [README](../README.md#let-your-agent-install-it-recommended).

## Manual installation

Run these commands in PowerShell.

1. Download and extract the package (about 4 MB). It runs on its own, without .NET:

   ```powershell
   cd $HOME
   Invoke-WebRequest https://github.com/lengmo23/RyzenPboStudio-MCP/releases/latest/download/RyzenPboStudio-MCP_Windows_x86_64.zip -OutFile RyzenPboStudio-MCP_Windows_x86_64.zip
   Expand-Archive RyzenPboStudio-MCP_Windows_x86_64.zip -DestinationPath .
   cd RyzenPboStudio-MCP
   ```

2. Add the MCP server to your agent. See [Client configuration](#client-configuration).

3. Copy both folders in `skills` to the skills directory of your agent. This example is for Claude Code. For Codex, change `.claude` to `.codex`:

   ```powershell
   $skills = "$HOME\.claude\skills"
   New-Item -ItemType Directory -Force $skills | Out-Null
   Copy-Item -Recurse -Force .\skills\* $skills
   ```

   If your agent does not support `SKILL.md` files, ask it to read the matching `SKILL.md` before it starts.

4. Restart your agent, then try [your first prompt](../README.md#your-first-prompt).

## Client configuration

Run the commands below in the `RyzenPboStudio-MCP` folder. In configuration files, replace the path with your own.

**Standard configuration**, used by most agents:

```json
{
  "mcpServers": {
    "ryzen-pbo-studio": {
      "command": "C:\\Users\\YOUR_NAME\\RyzenPboStudio-MCP\\RyzenPboStudio.Mcp.exe"
    }
  }
}
```

<details>
<summary>Claude Code</summary>

```powershell
claude mcp add --scope user ryzen-pbo-studio -- "$PWD\RyzenPboStudio.Mcp.exe"
```

</details>

<details>
<summary>Codex</summary>

```powershell
codex mcp add ryzen-pbo-studio -- "$PWD\RyzenPboStudio.Mcp.exe"
```

</details>

<details>
<summary>Cursor</summary>

Go to **Cursor Settings → MCP → New MCP Server** and use the standard configuration.

</details>

<details>
<summary>Gemini CLI</summary>

```powershell
gemini mcp add -s user ryzen-pbo-studio "$PWD\RyzenPboStudio.Mcp.exe"
```

</details>

<details>
<summary>VS Code</summary>

Run **MCP: Open User Configuration** from the Command Palette and add the server. VS Code uses `servers` instead of `mcpServers`:

```json
{
  "servers": {
    "ryzen-pbo-studio": {
      "type": "stdio",
      "command": "C:\\Users\\YOUR_NAME\\RyzenPboStudio-MCP\\RyzenPboStudio.Mcp.exe"
    }
  }
}
```

</details>

<details>
<summary>Other agents</summary>

Use the standard configuration. The location and format of the file depend on the agent, so check its MCP documentation.

</details>

## Updating

The MCP server and the skills are released together under one version number. Update both at the same time.

### Let your agent update it

```text
Update RyzenPboStudio-MCP for me: https://github.com/lengmo23/RyzenPboStudio-MCP

1. Find the EXE of ryzen-pbo-studio in your MCP configuration and read its product version.
2. Compare it with the latest release of the repository. If it is up to date, tell me and change nothing.
3. If there is a newer version, tell me what changed and whether AMD Ryzen PBO Studio needs an update too. Continue only after I agree.
4. Read the latest docs/installation.md in the repository and follow "Manual update". Keep the install location and the MCP configuration.
5. Tell me the old and new versions and remind me to restart you.

Only update it. Do not run tests or change any CPU or memory settings.
```

### Manual update

1. Download the latest package and replace the old files. If you installed it elsewhere, replace `$HOME` with the folder that contains `RyzenPboStudio-MCP`:

   ```powershell
   cd $HOME
   Invoke-WebRequest https://github.com/lengmo23/RyzenPboStudio-MCP/releases/latest/download/RyzenPboStudio-MCP_Windows_x86_64.zip -OutFile RyzenPboStudio-MCP_Windows_x86_64.zip
   Remove-Item .\RyzenPboStudio-MCP\old.exe -ErrorAction SilentlyContinue
   Rename-Item .\RyzenPboStudio-MCP\RyzenPboStudio.Mcp.exe old.exe
   Expand-Archive RyzenPboStudio-MCP_Windows_x86_64.zip -DestinationPath . -Force
   cd RyzenPboStudio-MCP
   ```

   Your agent may still be using the old EXE. Windows does not allow a running EXE to be overwritten, so it is renamed to `old.exe` first and deleted during the next update.

2. Repeat step 3 of [Manual installation](#manual-installation) to update the skills.
3. Restart your agent.
