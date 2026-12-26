# RyzenPboStudio-MCP

[English](README.md) | **简体中文**

让 AI 帮你超频 AMD Ryzen 处理器和 DDR5 内存。

通过本项目，各类支持 MCP 的 AI Agent（Agent Harness）都可以操作 [AMD Ryzen PBO Studio](https://github.com/lengmo23/RyzenPboStudio)：

- **AI 负责**：读取状态、调整 CPU 参数、运行稳定性测试、填写内存目标值。
- **你负责**：选择目标、确认风险、把内存参数写入 BIOS。

仓库包含两部分：

- **MCP Server**：让 AI 能操作软件。
- **Skill**：告诉 AI 按什么步骤超频，适合新手。

```text
AI Agent ⇄ RyzenPboStudio.Mcp（stdio）⇄ 命名管道 ⇄ AMD Ryzen PBO Studio
```

MCP Server 只转发请求，不访问硬件，也不需要管理员权限。范围检查和授权都由软件执行。

> [!WARNING]
> 不稳定的参数会导致死机、重启或数据丢失，内存参数不合适可能开不了机。让 AI 测试或写入前，请先保存工作。
>
> **AI 并非绝对正确。** 它给出的参数和结论仅供参考，请以压力测试和日常使用中的实际稳定性为准。出现报错、蓝屏或重启时，请退回上一组稳定的参数。内存设置写入 BIOS 前，请亲自核对每一项数值。

## 需要

- Windows 10 / 11 x64，Ryzen 5000 / 7000 / 9000 系列处理器。内存超频只支持 DDR5
- AMD Ryzen PBO Studio **4.1.0 或更高版本**
- 任意支持 stdio MCP 的 AI Agent，例如 Claude Code、Codex

不支持 PBO 的平台不能超 CPU，例如非 HX 的笔记本处理器和未开启 SMU 接口的 A620 / B840 主板。

## 安装

### 让 AI 安装（推荐）

把下面这段话复制到你的 Agent 中发送：

```text
请帮我安装 RyzenPboStudio-MCP：https://github.com/lengmo23/RyzenPboStudio-MCP

1. 先阅读仓库的 README.zh-CN.md，按“手动安装”一节操作。
2. 从仓库的 Releases 下载 RyzenPboStudio-MCP_Windows_x86_64.zip，解压到会长期保留的文件夹，不要放在临时目录。不需要安装 .NET、Git 等其他软件。
3. 把 MCP Server 添加到你自己的 MCP 配置，名称为 ryzen-pbo-studio，所有项目都能使用。不要改动其他配置。
4. 把 skills 中的两个文件夹复制到你的 skill 目录。
5. 完成后告诉我安装位置，并提醒我重新打开你。

这次只安装，不要运行测试，也不要修改任何 CPU 或内存参数。
```

安装完成后重新打开 Agent，再按“使用”一节开始。

### 手动安装

在 PowerShell 中依次运行：

1. 下载并解压安装包，约 4 MB，不需要安装 .NET：

   ```powershell
   cd $HOME
   Invoke-WebRequest https://github.com/lengmo23/RyzenPboStudio-MCP/releases/latest/download/RyzenPboStudio-MCP_Windows_x86_64.zip -OutFile RyzenPboStudio-MCP_Windows_x86_64.zip
   Expand-Archive RyzenPboStudio-MCP_Windows_x86_64.zip -DestinationPath .
   cd RyzenPboStudio-MCP
   ```
2. 把 MCP Server 添加到你的 Agent，按所用的 Agent 选一种。

   Claude Code：

   ```powershell
   claude mcp add --scope user ryzen-pbo-studio -- "$PWD\RyzenPboStudio.Mcp.exe"
   ```

   Codex：

   ```powershell
   codex mcp add ryzen-pbo-studio -- "$PWD\RyzenPboStudio.Mcp.exe"
   ```

   其他 Agent：在 MCP 配置中添加下面的内容，路径换成实际位置。配置文件的位置和格式以各 Agent 的说明为准。

   ```json
   {
     "mcpServers": {
       "ryzen-pbo-studio": {
         "command": "C:\\Users\\用户名\\RyzenPboStudio-MCP\\RyzenPboStudio.Mcp.exe"
       }
     }
   }
   ```
3. 把 `skills` 中的两个文件夹复制到 Agent 的 skill 目录。下面以 Claude Code 为例，Codex 把第一行的 `.claude` 改为 `.codex`，其他 Agent 换成它的 skill 目录：

   ```powershell
   $skills = "$HOME\.claude\skills"
   New-Item -ItemType Directory -Force $skills | Out-Null
   Copy-Item -Recurse -Force .\skills\* $skills
   ```

   Agent 不支持 `SKILL.md` 时，让它先阅读对应的 `SKILL.md` 再开始。
4. 重新打开 Agent。

### 更新

MCP Server 和 skill 一起发布，共用一个版本号。把下面这段话复制到你的 Agent 中发送：

```text
请帮我更新 RyzenPboStudio-MCP：https://github.com/lengmo23/RyzenPboStudio-MCP

1. 在你的 MCP 配置中找到 ryzen-pbo-studio 的 EXE，读取它的产品版本。
2. 和仓库最新 Release 的版本比较。已经是最新版就告诉我，不做任何改动。
3. 有新版时，先告诉我更新内容，以及是否需要更新 AMD Ryzen PBO Studio。我同意后再更新。
4. 阅读仓库最新的 README.zh-CN.md，按“手动更新”一节操作。安装位置和 MCP 配置保持不变。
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

   旧的 EXE 可能正被 Agent 使用，不能直接覆盖，所以先改名为 `old.exe`。它会在下次更新时删除。
2. 重做“手动安装”的第 3 步，更新 skill。
3. 重新打开 Agent。

## 使用

### 开始

1. 保存工作，关闭其他高负载程序。
2. 打开 AMD Ryzen PBO Studio，在“设置 → MCP 控制”中打开开关。只需打开一次，重启后保持打开。
3. 在 Agent 中直接说要做什么：
   - “查看我的 CPU 调校状态”：只读取，不写入。第一次使用建议先说这句，确认连接正常
   - “帮我超频”
   - “帮我超内存”
4. 按 AI 的提问做选择。工具由 AI 自己调用，不需要记工具名。

测试期间请保持软件窗口打开，不要收到托盘，也不要运行其他高负载程序。

### 超频流程

| 步骤            | AI 做什么                                  | 你做什么                                            |
| --------------- | ------------------------------------------ | --------------------------------------------------- |
| 1. 了解 CPU     | 读取型号、频率、CO 和 PBO                  | 选择超 CPU                                          |
| 2. 确认 PBO     | 推荐并写入 PPT / TDC / EDC                 | 决定是否接受推荐值                                  |
| 3. 确认目标     | 询问目标                                   | 选择频率、温度，以及电压保守、中等还是极限          |
| 4. 限制 CCD1    | 限制 CCD1 的最高频率，仅双 CCD             | 决定是否接受                                        |
| 5. 电压对齐     | 自动降低 CO，再检查和补救                  | 等待约 10 分钟，双 CCD 约 20 分钟，期间不要使用电脑 |
| 6. 测频率和温度 | 运行短时测试，按结果调整 CO 或 FMax        | 温度超过目标时，决定是否接受                        |
| 7. 顺序测试     | 运行稳定性测试，报错时由软件调高 CO 并重跑 | 等待约 80 分钟，报错重跑会更久                      |
| 8. 复测和保存   | 再测一次温度，列出前后对比                 | 决定是否保存并开启开机应用                          |

### 超内存流程

1. 先学会清 CMOS，并用手机拍下 BIOS 里的重要设置。内存参数不合适时，电脑可能开不了机。
2. AI 读取内存信息，询问颗粒版本，再推荐 EXPO 或预设，由你选择。
3. AI 把目标值填入软件的“内存超频”页。
4. 你核对目标值，点击“写入 BIOS”，再重启。需要先在设置中开启专家模式。
5. 重启后黑屏几分钟是正常的，请等满 10 分钟再处理。
6. 进入系统后，重新打开软件，让 AI 核对参数是否生效。
7. 自己运行 TM5，跑完整套且 0 报错才算通过。

### 死机或重启后继续

1. 重新打开软件，出现“检测到中断的测试”时选“交给 AI”。没有出现时，确认 MCP 控制已打开。
2. 在原来的目录打开 Agent，让 AI 继续。AI 会读取之前的记录 `ryzen-tuning.md` 或 `ryzen-memory.md`。

## 授权

“MCP 控制”默认关闭，关闭时 AI 无法连接。打开时软件会说明风险并要求确认一次，之后 AI 可以使用全部工具，不再逐次询问。开关在重启后保持打开，不用时请手动关闭。

直接写入时，CO 和 Curve Shaper 每次最多降低 5。电压对齐会自动逐步降低 CO，幅度可能大得多。台式机的 PPT / TDC / EDC 最高可调到推荐值（单 CCD 162 W / 120 A / 180 A，双 CCD 270 W / 210 A / 255 A）；需要更高的值，或要提高 FMax，请先在软件中设好，再打开 MCP 控制。MCP 控制已经打开时，先关闭再打开。AI 可以填写内存目标值，但写入 BIOS 只能由用户在软件中点击。

## Skill

| Skill                   | 用途                                           |
| ----------------------- | ---------------------------------------------- |
| `ryzen-pbo-tuning`    | CPU 超频：PBO、电压对齐、CO 和稳定性测试       |
| `ryzen-memory-tuning` | DDR5 内存超频：EXPO、预设、PMIC 电压检查和验证 |

## 工具

| 工具                                        | 作用                                                               |
| ------------------------------------------- | ------------------------------------------------------------------ |
| `get_status`                              | CPU、正在运行的任务、中断的测试、开机应用开关、界面语言和按钮名称   |
| `get_monitor`                             | 频率、电压、温度、功耗                                             |
| `get_tuning`                              | 当前 CO / PBO / Curve Shaper 和可写范围                            |
| `get_log`                                 | 运行日志                                                           |
| `get_test_result`                         | 测试或测量的进度与结果                                             |
| `start_test` / `stop_test`              | 开始 / 停止稳定性测试                                              |
| `start_measure`                           | 单核测量                                                           |
| `start_htfmax`                            | HTFmax 测试                                                        |
| `start_align`                             | 电压对齐，可选起始 CO                                              |
| `limit_ccd`                               | 限制单个 CCD 或其中几个核心的频率，或撤销 AI 设的限制              |
| `save_profile` / `load_profile`         | 保存当前的 CO / PBO / Curve Shaper，或把已保存的值载入界面         |
| `set_startup`                             | 开关“开机应用 PBO”和“开机应用 CCD 限频”                        |
| `set_options`                             | 修改报错回退步进、退出前确认、关闭到托盘、启动时隐藏窗口、检查更新 |
| `get_memory` / `list_memory_presets`    | 读取内存信息、列出内存预设                                         |
| `fill_memory`                             | 用 EXPO、预设、配置文件或自定义值填写内存目标值，不写入 BIOS       |
| `export`                                  | 导出内存配置或 SPD 报告                                            |
| `apply_co` / `apply_pbo` / `apply_cs` | 写入 CO / PBO 限制 / Curve Shaper                                  |

## 常见问题

**使用前要重置 BIOS 吗？**

不用。在软件里写入和在 BIOS 里设置，效果相同。

**重启后参数还在吗？**

CO、CS 和 PBO 是软生效，立即起作用，重启后失效，需要打开软件再次应用，也可以开启“开机应用 PBO”。内存参数会写进 BIOS，重启后才生效，之后一直有效。

**软件要一直开着吗？**

应用 CO / CS / PBO 参数后就可以关闭，参数在重启前一直有效。AI 对齐和测试期间需要保持打开。

**通过测试就绝对稳定吗？**

不是。日常使用中出现死机，把 CO 整体调高 2 到 3。内存超频后请自己运行 TM5 验证。

## 连接不上

提示 `not_connected` 时，依次检查：

1. 软件已打开并完成启动。
2. “MCP 控制”已打开。
3. 软件与 Agent 使用同一个 Windows 用户。

提示 `protocol_mismatch` 时，按提示更新软件或本项目。

## 从源码构建和测试

需要 [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)，打包还需要 Visual Studio 的 C++ 生成工具。下面的命令在源码根目录运行。

生成安装包，输出到 `release` 文件夹：

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\pack-release.ps1
```

不用真实硬件试用：先关闭 AMD Ryzen PBO Studio，再运行模拟后端。它使用虚构的 8 核 CPU，不访问硬件：

```powershell
dotnet run --project .\tests\RyzenPboStudio.Mcp.Tests -- --serve
```

运行自动测试：

```powershell
dotnet run --project .\tests\RyzenPboStudio.Mcp.Tests
```

## 许可

[GPL-3.0](LICENSE)。使用 [MCP C# SDK](https://github.com/modelcontextprotocol/csharp-sdk)（Apache-2.0）和 .NET 的部分组件（MIT），完整许可见 [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt)。
