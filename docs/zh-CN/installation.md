# 安装

[English](../installation.md) | **简体中文**

- [手动安装](#手动安装)
- [客户端配置](#客户端配置)
- [更新](#更新)

想让 AI 自己安装，请使用 [README](../../README.zh-CN.md#快速开始) 中的指令。

## 手动安装

在 PowerShell 中运行。第 1 步会从同一版本下载 ZIP 和校验文件，核对 SHA-256 并解压到临时文件夹。无需安装 .NET。

1. 复制并运行整段命令。出现错误时，请先停止，解决问题后再重试。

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

2. 把 MCP Server 添加到你的 Agent，见[客户端配置](#客户端配置)。

3. 把 `skills` 中的两个文件夹复制到 Agent 的 skill 目录。下面以 Claude Code 为例，Codex 把 `.claude` 改为 `.codex`：

   ```powershell
   $skills = "$HOME\.claude\skills"
   New-Item -ItemType Directory -Force $skills | Out-Null
   Copy-Item -Recurse -Force .\skills\* $skills
   ```

   Agent 不支持 `SKILL.md` 时，让它先阅读对应的 `SKILL.md` 再开始。

4. 重新打开 Agent，然后试试[第一句话](../../README.zh-CN.md#第一句话)。

## 客户端配置

在 `RyzenPboStudio-MCP` 文件夹中运行下面的命令。使用配置文件时，把路径换成实际位置。

**标准配置**，适用于大多数 Agent：

```json
{
  "mcpServers": {
    "ryzen-pbo-studio": {
      "command": "C:\\Users\\用户名\\RyzenPboStudio-MCP\\RyzenPboStudio.Mcp.exe"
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

打开 **Cursor Settings → MCP → New MCP Server**，填入标准配置。

</details>

<details>
<summary>Gemini CLI</summary>

```powershell
gemini mcp add -s user ryzen-pbo-studio "$PWD\RyzenPboStudio.Mcp.exe"
```

</details>

<details>
<summary>VS Code</summary>

在命令面板中运行 **MCP: Open User Configuration**，再添加 MCP Server。VS Code 使用 `servers`，不是 `mcpServers`：

```json
{
  "servers": {
    "ryzen-pbo-studio": {
      "type": "stdio",
      "command": "C:\\Users\\用户名\\RyzenPboStudio-MCP\\RyzenPboStudio.Mcp.exe"
    }
  }
}
```

</details>

<details>
<summary>其他 Agent</summary>

使用标准配置。配置文件的位置和格式以各 Agent 的 MCP 说明为准。

</details>

## 更新

MCP Server 和 skill 一起发布，共用一个版本号，请同时更新。

### 让 AI 更新

```text
请帮我更新 RyzenPboStudio-MCP：https://github.com/lengmo23/RyzenPboStudio-MCP

1. 在你的 MCP 配置中找到 ryzen-pbo-studio 的 EXE，读取它的产品版本。
2. 和仓库最新 Release 的版本比较。已经是最新版就告诉我，不做任何改动。
3. 有新版时，先告诉我更新内容，以及是否需要更新 AMD Ryzen PBO Studio。我同意后再更新。
4. 阅读仓库最新的 docs/zh-CN/installation.md，按“手动更新”操作。只下载我确认的版本，用同一版本的校验文件核对 ZIP 的 SHA-256，通过后再更新 EXE 和两个 skill。保留原安装位置和 MCP 配置。
5. 完成后告诉我新旧版本，并提醒我重新打开你。

这次只更新，不要运行测试，也不要修改任何 CPU 或内存参数。
```

### 手动更新

1. 复制[手动安装](#手动安装)第 1 步的整段命令。把 `$update = $false` 改为 `$update = $true`，把 `$folder` 设为原 EXE 所在文件夹的完整路径。要指定版本，可把 `$tag` 那一行改为对应标签，例如 `$tag = 'v1.0.0'`。修改后运行整段命令。
2. 只有命令成功后，才按手动安装第 3 步更新两个 skill。无需重新配置 MCP。
3. 重新打开 Agent。

如果 Windows 提示文件正在使用，请关闭占用它的 Agent 或编辑器后重试。下载、校验或解压失败，或 EXE 被占用而无法替换时，原安装保持不变。复制其他文件失败时，脚本会恢复原 EXE，请重试以完成文档和 skill 的更新。
