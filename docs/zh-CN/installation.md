# 安装

[English](../installation.md) | **简体中文**

- [手动安装](#手动安装)
- [客户端配置](#客户端配置)
- [更新](#更新)

想让 AI 自己安装，请使用 [README](../../README.zh-CN.md#快速开始) 中的指令。

## 手动安装

在 PowerShell 中依次运行以下命令。

1. 下载并解压安装包，约 4 MB，不需要安装 .NET：

   ```powershell
   cd $HOME
   Invoke-WebRequest https://github.com/lengmo23/RyzenPboStudio-MCP/releases/latest/download/RyzenPboStudio-MCP_Windows_x86_64.zip -OutFile RyzenPboStudio-MCP_Windows_x86_64.zip
   Expand-Archive RyzenPboStudio-MCP_Windows_x86_64.zip -DestinationPath .
   cd RyzenPboStudio-MCP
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
4. 阅读仓库最新的 docs/zh-CN/installation.md，按“手动更新”一节操作。安装位置和 MCP 配置保持不变。
5. 完成后告诉我新旧版本，并提醒我重新打开你。

这次只更新，不要运行测试，也不要修改任何 CPU 或内存参数。
```

### 手动更新

1. 下载最新的安装包，覆盖旧文件。安装在其他位置时，把 `$HOME` 换成 `RyzenPboStudio-MCP` 所在的文件夹：

   ```powershell
   cd $HOME
   Invoke-WebRequest https://github.com/lengmo23/RyzenPboStudio-MCP/releases/latest/download/RyzenPboStudio-MCP_Windows_x86_64.zip -OutFile RyzenPboStudio-MCP_Windows_x86_64.zip
   Remove-Item .\RyzenPboStudio-MCP\old.exe -ErrorAction SilentlyContinue
   Rename-Item .\RyzenPboStudio-MCP\RyzenPboStudio.Mcp.exe old.exe
   Expand-Archive RyzenPboStudio-MCP_Windows_x86_64.zip -DestinationPath . -Force
   cd RyzenPboStudio-MCP
   ```

   旧的 EXE 可能正被 Agent 使用，Windows 不允许覆盖运行中的 EXE，所以先改名为 `old.exe`。它会在下次更新时删除。

2. 重做[手动安装](#手动安装)的第 3 步，更新 skill。
3. 重新打开 Agent。
