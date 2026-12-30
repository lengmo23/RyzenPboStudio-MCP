# RyzenPboStudio-MCP

[![Release](https://img.shields.io/github/v/release/lengmo23/RyzenPboStudio-MCP?label=Release&color=2f80ed)](https://github.com/lengmo23/RyzenPboStudio-MCP/releases/latest)
[![CI](https://github.com/lengmo23/RyzenPboStudio-MCP/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/lengmo23/RyzenPboStudio-MCP/actions/workflows/ci.yml)
![Windows 10 / 11 x64](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078D4)
[![License](https://img.shields.io/badge/License-GPL--3.0-A42E2B)](LICENSE)

[English](README.md) | **简体中文**

RyzenPboStudio-MCP 让 AI Agent 帮你超频 AMD Ryzen 处理器和 DDR5 内存。它是 [AMD Ryzen PBO Studio](https://github.com/lengmo23/RyzenPboStudio) 的 [Model Context Protocol](https://modelcontextprotocol.io)（MCP）Server，并附带引导 AI 完成整个流程的 skill，没有超频经验也能使用。

[安装](docs/zh-CN/installation.md) | [更新](docs/zh-CN/installation.md#更新) | [使用指南](docs/zh-CN/usage.md) | [工具说明](docs/zh-CN/tool-reference.md) | [故障排查](docs/zh-CN/troubleshooting.md) | [参与贡献](docs/zh-CN/CONTRIBUTING.md)

## 主要功能

- **CPU 调参**：设置 PBO 限制、Curve Optimizer（CO）和 Curve Shaper，对齐核心电压，并按 CCD 比较对齐前后的频率和电压。
- **稳定性测试**：按任务 ID 跟踪 y-cruncher 测试，区分哪些核心报过错、哪些核心随组回退了 CO。
- **内存调参**：读取 DDR5 内存条、EXPO / XMP 档位和预设，填写目标值供你核对。
- **死机恢复**：死机或重启后，根据 AI 保存的记录继续。
- **由你控制的限制**：每次写入都由 AMD Ryzen PBO Studio 检查。内存设置只能由你写入 BIOS。

## 注意事项

> [!WARNING]
> 不稳定的参数会导致死机、重启或数据丢失，内存参数不合适可能开不了机。让 AI 测试或写入前，请先保存工作。
>
> **AI 并非绝对正确。** 它给出的参数和结论仅供参考，请以压力测试和日常使用中的实际稳定性为准。出现报错、蓝屏或重启时，请退回上一组稳定的参数。内存设置写入 BIOS 前，请亲自核对每一项数值。

授权默认关闭。在 AMD Ryzen PBO Studio 中打开“MCP 控制”后，AI 可以使用全部工具，不再逐次询问。开关在重启后保持打开，不用时请手动关闭。见[权限和限制](#权限和限制)。

## 运行要求

- Windows 10 / 11 x64
- Ryzen 5000、7000 或 9000 系列处理器。内存调参只支持 DDR5
- [AMD Ryzen PBO Studio](https://github.com/lengmo23/RyzenPboStudio/releases/latest) **4.1.0 或更高版本**。托盘测试监控和睡眠恢复功能需要 4.1.1 或更高版本。逐项验证 PBO 回读值、逐核报错记录和对齐前后对比需要 4.1.2 或更高版本。
- 支持 stdio MCP 的 AI Agent，例如 Claude Code、Codex、Cursor、Gemini CLI 或 VS Code

不支持 PBO 的平台不能进行 CPU 调参，例如非 HX 的笔记本处理器，以及未开放 SMU 接口的 A620 / B840 主板。

## 快速开始

### 让 AI 安装（推荐）

把下面这段话发给能在电脑上执行命令的 Agent：

```text
请帮我安装 RyzenPboStudio-MCP：https://github.com/lengmo23/RyzenPboStudio-MCP

1. 阅读仓库的 docs/zh-CN/installation.md，按“手动安装”操作。如果已经安装，请停下并告诉我如何更新。
2. 从同一版本的 Release 下载 RyzenPboStudio-MCP_Windows_x86_64.zip 和校验文件。核对 SHA-256，通过后再解压，安装到长期保留的文件夹。不需要另装 .NET 或 Git。
3. 把 MCP Server 添加到你自己的 MCP 配置，名称为 ryzen-pbo-studio，所有项目都能使用。不要改动其他配置。
4. 把 skills 中的两个文件夹复制到你的 skill 目录。如果不能自动加载 SKILL.md，请告诉我文件位置。
5. 完成后告诉我安装位置，并提醒我重新打开你。

这次只安装，不要运行测试，也不要修改任何 CPU 或内存参数。
```

### 自己安装

按照[安装说明](docs/zh-CN/installation.md)操作。标准 MCP 配置如下：

```json
{
  "mcpServers": {
    "ryzen-pbo-studio": {
      "command": "C:\\Users\\用户名\\RyzenPboStudio-MCP\\RyzenPboStudio.Mcp.exe"
    }
  }
}
```

### 第一句话

1. 打开 AMD Ryzen PBO Studio，在“设置 → MCP 控制”中打开开关。只需打开一次。
2. 重新打开 Agent，输入：

   ```text
   查看我的 CPU 调校状态。
   ```

确认回复中显示了你的 CPU 型号和当前设置。这句话只读取数据。也可以说“查看我的内存参数”。准备好后，可以说“帮我超频 CPU”或“帮我超内存”。后续流程见[使用指南](docs/zh-CN/usage.md)。

## Skill

| Skill | 用途 |
| --- | --- |
| [`ryzen-pbo-tuning`](skills/ryzen-pbo-tuning/SKILL.md) | CPU 调参：PBO 限制、电压对齐、CO 和稳定性测试 |
| [`ryzen-memory-tuning`](skills/ryzen-memory-tuning/SKILL.md) | DDR5 内存调参：EXPO、预设、PMIC 电压检查和验证 |

Skill 用英文编写，会要求 AI 用你的语言回复，并使用软件中显示的按钮名称。

调校 CPU 时，AI 会逐项核对请求的 PBO 限制与实际读数，并分别说明稳定性测试是否通过、温度是否达标。

## 工具

搭配主软件 4.1.2 使用时，`get_monitor` 和 `get_test_result` 会标明 EDC 估算值，保留原始读数并单独返回设定上限。

RyzenPboStudio-MCP 1.0.2 提供 22 个工具。参数和限制见[工具说明](docs/zh-CN/tool-reference.md)。

- **状态和结果**（5 个工具）
  - `get_status`、`get_monitor`、`get_tuning`、`get_log`、`get_test_result`
- **测试和测量**（5 个工具）
  - `start_test`、`start_measure`、`start_align`、`start_htfmax`、`stop_test`
- **CPU 调参**（4 个工具）
  - `apply_co`、`apply_pbo`、`apply_cs`、`limit_ccd`
- **内存**（3 个工具）
  - `get_memory`、`list_memory_presets`、`fill_memory`
- **配置和软件设置**（5 个工具）
  - `save_profile`、`load_profile`、`set_startup`、`set_options`、`export`

## 权限和限制

```text
AI Agent ⇄ RyzenPboStudio.Mcp.exe（stdio）⇄ 命名管道 ⇄ AMD Ryzen PBO Studio ⇄ 硬件
```

MCP Server 只转发请求，不访问硬件，也不需要管理员权限。以下限制由 AMD Ryzen PBO Studio 执行：

| 设置 | AI 可以做什么 |
| --- | --- |
| CO 和 Curve Shaper | 每次写入最多将每个值降低 5。电压对齐会自动逐步降低 CO，幅度可能大得多 |
| 台式机 PPT / TDC / EDC | 每项上限取初始值和推荐值中较高的一个。单 CCD 推荐 162 W / 120 A / 180 A，双 CCD 推荐 270 W / 210 A / 255 A |
| Fmax、Scalar 和笔记本功耗及电流限制 | 不能超过初始值。软件在启动或打开 MCP 控制时读取初始值，实际上限见 `get_tuning` → `limits.pbo_ceiling` |
| 内存 | 填写目标值。只有你能点击“写入 BIOS” |
| MCP 控制和专家模式 | 不能操作，只能由你切换 |

## 参与贡献

欢迎在 [Issues](https://github.com/lengmo23/RyzenPboStudio-MCP/issues) 反馈问题和建议。从源码构建，或在没有真实硬件的情况下试用，见[参与贡献](docs/zh-CN/CONTRIBUTING.md)。

## 许可

[GPL-3.0](LICENSE)。安装包还包含 [MCP C# SDK](https://github.com/modelcontextprotocol/csharp-sdk)（Apache-2.0）和 .NET 的部分组件（MIT），见 [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt)。
