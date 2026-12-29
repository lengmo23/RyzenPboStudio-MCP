# 参与贡献

[English](../CONTRIBUTING.md) | **简体中文**

欢迎在 [Issues](https://github.com/lengmo23/RyzenPboStudio-MCP/issues) 反馈问题和建议。AMD Ryzen PBO Studio 本身的问题，请提交到[它的仓库](https://github.com/lengmo23/RyzenPboStudio/issues)。

## 仓库结构

| 路径 | 内容 |
| --- | --- |
| `src/RyzenPboStudio.Mcp` | MCP Server |
| `skills` | Skill，单独安装到 Agent |
| `tests/RyzenPboStudio.Mcp.Tests` | 自动测试和模拟后端 |
| `scripts` | 打包脚本 |
| `.github/workflows/ci.yml` | Windows 构建、文档检查和模拟测试 |
| `docs` | 文档 |

范围检查和授权由 AMD Ryzen PBO Studio 负责，不放在 MCP Server 中。

## 自动检查

提交 PR、推送到 `main`、推送 `v*` 标签或手动触发时，[GitHub Actions](https://github.com/lengmo23/RyzenPboStudio-MCP/actions/workflows/ci.yml) 会测试源码版、检查文档、生成 Native AOT 安装包，并测试从 ZIP 中解压出的 EXE。它还会核对校验值、包内文件和版本标签。工作流只有读取权限，不会创建或发布 Release。

只检查文档时，安装 .NET 8 SDK 后在仓库根目录运行以下命令。

```powershell
dotnet run --project .\tests\RyzenPboStudio.Mcp.Tests -- --check-docs
```

- 两份 README 和工具说明中的工具列表应与服务端的 `tools/list` 一致。工具说明还需匹配参数类型、必填项和工具标记。
- 中英文文档的文件、标题层级、表格行列、数值以及 PowerShell 和 JSON 示例应对应。本地链接和锚点应有效。
- 两个 skill 的 **Language and UI names** 章节应完全一致。发布说明中的最低主软件版本应与 README 一致，更新日志链接应指向当前 MCP 版本。

翻译含义和主软件行为变化仍需人工复核。

## 构建和测试

需要 [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)。MCP Server 会编译成原生 EXE，所以打包还需要 Visual Studio 的 C++ 生成工具。以下命令在仓库根目录运行，都不访问真实硬件。

用模拟后端运行自动测试：

```powershell
dotnet run --project .\tests\RyzenPboStudio.Mcp.Tests
```

用虚构的 8 核 CPU 配合 Agent 试用。请先关闭 AMD Ryzen PBO Studio：

```powershell
dotnet run --project .\tests\RyzenPboStudio.Mcp.Tests -- --serve
```

打包脚本会先检查文档，通过后才会替换 `release` 目录。检查失败时，请按提示修正文件，再次运行以下命令。

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\pack-release.ps1
```

测试打包后的 EXE：

```powershell
dotnet run --project .\tests\RyzenPboStudio.Mcp.Tests -- "$PWD\release\RyzenPboStudio-MCP\RyzenPboStudio.Mcp.exe"
```

## JSON 类型

原生 EXE 没有基于反射的 JSON 序列化。工具参数中用到的新类型都要登记到 `StudioJson.cs`，源码版和打包后的 EXE 都要测试。

## 版本

MCP Server 和 skill 共用 `RyzenPboStudio.Mcp.csproj` 中的 `<Version>`。发布标签是在版本号前加 `v`。

| 改动 | 示例 |
| --- | --- |
| Skill 文字或问题修复 | `1.0.0` → `1.0.1` |
| 新工具或新流程 | `1.0.1` → `1.1.0` |
| 要求更高版本的 AMD Ryzen PBO Studio | `1.1.0` → `2.0.0` |

修改工具时，同步更新中英文[工具说明](tool-reference.md)和 README。

## 发布

1. 设置 `<Version>`，更新 `.github/release-notes.md`，并让 **Full Changelog** 链接指向新标签。
2. 测试源码版，打包并测试包内 EXE，提交并推送已检查的改动。
3. 等同一提交的 CI 通过后再创建草稿。发布前请核对草稿。

   ```powershell
   $v = ([xml](Get-Content .\src\RyzenPboStudio.Mcp\RyzenPboStudio.Mcp.csproj -Raw)).Project.PropertyGroup.Version
   gh release create "v$v" --draft --target main --title "Ryzen PBO Studio MCP $v" --notes-file .github\release-notes.md .\release\RyzenPboStudio-MCP_Windows_x86_64.zip ".\release\RyzenPboStudio-MCP_${v}_checksums.txt"
   ```

| 部分 | 格式 |
| --- | --- |
| 标签 | `v1.0.0` |
| 标题 | `Ryzen PBO Studio MCP 1.0.0` |
| 安装包 | `RyzenPboStudio-MCP_Windows_x86_64.zip`，文件名固定，保证下载链接一直有效 |
| 校验文件 | `RyzenPboStudio-MCP_1.0.0_checksums.txt`（SHA-256） |
| 正文 | 只用英文。包括 **Highlights**、**What's Changed**（每项改动一行）和 **Full Changelog**（附 `compare/v1.0.0...v1.0.1` 形式的链接） |
