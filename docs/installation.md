# Installation

**English** | [简体中文](zh-CN/installation.md)

- [Manual installation](#manual-installation)
- [Client configuration](#client-configuration)
- [Updating](#updating)

To let your agent do the work, use the prompt in the [README](../README.md#let-your-agent-install-it-recommended).

## Manual installation

Use PowerShell. Step 1 downloads the ZIP and checksum file from the same release, checks the SHA-256 hash and extracts the package to a temporary folder. You do not need to install .NET.

1. Copy and run the entire block. If an error appears, stop and resolve it before trying again.

   ```powershell
   & {
       $ErrorActionPreference = 'Stop'
       $folder = "$HOME\RyzenPboStudio-MCP"
       $update = $false
       $exe = 'RyzenPboStudio.Mcp.exe'
       if ($update) {
           if (!(Test-Path -LiteralPath "$folder\$exe" -PathType Leaf)) { throw 'Check the install path.' }
       } elseif (Test-Path -LiteralPath $folder) { throw 'Folder exists. See Manual update.' }

       $repo = 'lengmo23/RyzenPboStudio-MCP'
       $tag = (Invoke-RestMethod -UseBasicParsing "https://api.github.com/repos/$repo/releases/latest").tag_name
       $url = "https://github.com/$repo/releases/download/$tag"
       $zip = 'RyzenPboStudio-MCP_Windows_x86_64.zip'
       $sums = "RyzenPboStudio-MCP_$($tag.TrimStart('v'))_checksums.txt"
       $work = Join-Path (Split-Path $folder) "ryzen-mcp-$([guid]::NewGuid())"
       New-Item -ItemType Directory -Path $work | Out-Null
       try {
           foreach ($file in $zip, $sums) {
               Invoke-WebRequest -UseBasicParsing "$url/$file" -OutFile "$work\$file"
           }
           $hash = (Get-FileHash -LiteralPath "$work\$zip" -Algorithm SHA256).Hash
           if ((Get-Content -LiteralPath "$work\$sums" -Raw).Trim() -ne "$hash  $zip") { throw 'SHA-256 mismatch.' }
           Expand-Archive -LiteralPath "$work\$zip" -DestinationPath $work
           $src = "$work\RyzenPboStudio-MCP"
           foreach ($file in $exe, 'skills\ryzen-pbo-tuning\SKILL.md', 'skills\ryzen-memory-tuning\SKILL.md') {
               if (!(Test-Path -LiteralPath "$src\$file" -PathType Leaf)) { throw "Missing $file" }
           }

           if ($update) {
               [IO.File]::Replace("$src\$exe", "$folder\$exe", "$work\previous.exe")
               try {
                   Get-ChildItem -LiteralPath $src | Where-Object Name -ne $exe | Copy-Item -Destination $folder -Recurse -Force
               } catch {
                   [IO.File]::Replace("$work\previous.exe", "$folder\$exe", "$work\failed.exe")
                   throw
               }
           } else {
               Move-Item -LiteralPath $src -Destination $folder
           }
           Set-Location -LiteralPath $folder
       } finally {
           if ((Test-Path -LiteralPath "$work\previous.exe") -and !(Test-Path -LiteralPath "$folder\$exe")) {
               Move-Item -LiteralPath "$work\previous.exe" -Destination "$folder\$exe"
           }
           Remove-Item -LiteralPath $work -Recurse -Force
       }
   }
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
4. Follow "Manual update" in the latest docs/installation.md. Use the release I approved and verify the ZIP against its SHA-256 checksum from that release before updating the EXE and both skills. Keep the install location and MCP configuration.
5. Tell me the old and new versions and remind me to restart you.

Only update it. Do not run tests or change any CPU or memory settings.
```

### Manual update

1. Copy the entire block in step 1 of [Manual installation](#manual-installation). Change `$update = $false` to `$update = $true` and set `$folder` to the full path of the folder containing your installed EXE. To select a specific release, replace the `$tag` line with its tag, for example `$tag = 'v1.0.0'`. Run the edited block.
2. Only after the command succeeds, repeat step 3 of the manual installation to update both skills. Keep your MCP configuration.
3. Restart your agent.

If Windows reports that a file is in use, close the agent or editor using it and retry. A failed download, checksum check, extraction or locked EXE leaves the installation intact. If copying the other files fails, the script restores the previous EXE. Retry the update to finish copying the documentation and skills.
