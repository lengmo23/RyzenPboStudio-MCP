# 工具说明

[English](../tool-reference.md) | **简体中文**

这些工具由 AI 自己选择和调用，你不需要记工具名。

参数名须与下文一致。遇到未知参数名时，MCP Server 会在转发前拒绝整个请求，数组元素中的字段名也会检查。

**只读**的工具不会修改任何设置。标有**可能影响系统**的工具会写入设置，或在参数不稳定时导致死机。所有限制都由 AMD Ryzen PBO Studio 执行。

- **[状态和结果](#状态和结果)**（5 个工具）
  - [`get_status`](#get_status)
  - [`get_monitor`](#get_monitor)
  - [`get_tuning`](#get_tuning)
  - [`get_log`](#get_log)
  - [`get_test_result`](#get_test_result)
- **[测试和测量](#测试和测量)**（5 个工具）
  - [`start_test`](#start_test)
  - [`start_measure`](#start_measure)
  - [`start_align`](#start_align)
  - [`start_htfmax`](#start_htfmax)
  - [`stop_test`](#stop_test)
- **[CPU 调参](#cpu-调参)**（4 个工具）
  - [`apply_co`](#apply_co)
  - [`apply_pbo`](#apply_pbo)
  - [`apply_cs`](#apply_cs)
  - [`limit_ccd`](#limit_ccd)
- **[内存](#内存)**（3 个工具）
  - [`get_memory`](#get_memory)
  - [`list_memory_presets`](#list_memory_presets)
  - [`fill_memory`](#fill_memory)
- **[配置和软件设置](#配置和软件设置)**（5 个工具）
  - [`save_profile`](#save_profile)
  - [`load_profile`](#load_profile)
  - [`set_startup`](#set_startup)
  - [`set_options`](#set_options)
  - [`export`](#export)

## 状态和结果

### `get_status`

**只读**

返回 CPU 和核心信息、正在运行的测试或测量、中断的测试、因死机中断后由用户交给 AI 的测试（`handed_over_test`）、上一次写入的 CO、开机应用开关、软件设置，以及当前不能测试或写入的原因（`blocked_by`）。`labels` 是界面英文名称与软件中显示名称的对照，`lang_file` 是用来查找其他名称的语言文件，英文界面时为 null。请最先调用它，死机、重启或断开连接后也要重新调用。

**参数：** 无

### `get_monitor`

**只读**

`data` 包含最新的 CPU 读数。`htf_limited` 为 true 表示高温频率墙（HTFmax）正在降低频率，`htf_cap_mhz` 是当前温度下的上限。`bclk_mhz` 是核心的实际外频（BCLK2），超外频时高于 100.2。`fmax_mhz` 按 100 MHz 外频计。`stale` 为 true 时读数已过期，请打开软件窗口，等待刷新。

主软件 4.1.2 起，`edc_a` 与监控界面一致。`edc_estimated` 为 true 时用「≈」标明估算，原始读数见 `edc_raw_a`。否则 `edc_a` 为原始读数或 `null`。核对设定上限时使用 `edc_limit_a`。旧版可能缺少新增字段。

**参数：** 无

### `get_tuning`

**只读**

返回从 CPU 读取的每核 CO、PBO 限制、Curve Shaper 和 CCD 频率限制，以及 AI 可以写入的范围。请勿将 `null` 当作 0。主软件 4.1.2 起，`pbo_status` 逐项返回 `ok`（读数有效）、`unsupported`（不支持）、`read_failed`（暂时读取失败）、`layout_unknown`（无法识别 PM Table 布局）或 `invalid_data`（数据无效）。只有 `ok` 对应的值可用。

**参数：** 无

### `get_log`

**只读**

省略 `after` 时返回最新的日志。继续读取时，将上次返回的 `next_after` 传给 `after`。用 `limit` 指定每次读取的行数。只要 `next_after` 仍在递增且小于 `last_seq`，就继续翻页。`missed` 为正数表示有日志缺失。

**参数：**

- `after`（integer，可选）：返回此序号之后的行
- `limit`（integer，可选）：行数，1 到 500，默认 100

### `get_test_result`

**只读**

用启动任务时返回的 `id` 查询进度。压力测试看 `test.outcome`。结果为 `passed` 且 `test.events` 中有 CO 回退记录时，通过测试的是最终的 `test.co`。`test.stats` 按测试汇总满载时的频率、温度、功耗、电流和 HTFmax 限频情况。即使测试通过，也要逐阶段核对平均温度 `avg_temp_c` 和最高温度 `max_temp_c` 是否符合约定的温度目标。

每个阶段中，`max_edc_estimated` 为 true 时，`max_edc_a` 为最大估算值。`max_edc_raw_a` 单独统计全部有效原始读数的最大值，包含未能估算的样本。整段没有估算值时，两项都返回原始最大值或 `null`，标记为 false。估算最大值不能用来判断实际峰值电流。

单核测量、电压对齐和 HTFmax 测试看 `measurement.outcome`，详情见 `measurement.cores` 或 `measurement.htfmax`。睡眠唤醒后，先用 `get_status` 和 `get_tuning` 核对状态和参数。

主软件 4.1.2 起在协议 1 中增加以下数据。旧版省略这些字段。字段缺失或为 `null` 时，请使用上面的原有字段，切勿将缺失读数填为 0。

**压力测试 · `test.core_stats`**

| 字段 | 含义 |
| --- | --- |
| `started_at`、`elapsed_seconds`、`passed_rounds` | 开始时间、已用秒数，以及当前阶段按当前配置连续通过的轮数。 |
| `named_errors`、`unlocated_crashes` | 各核心被点名报错的总次数，以及无法定位核心的崩溃次数。一次报错可能点名多个核心。异常恢复不重复计为崩溃。 |
| `cores` | 列出所有启用核心的 `core`、所属 `ccd`、是否在当前阶段测试范围内 `in_scope`、初始值 `initial_co` 和当前值 `current_co`。编号保留屏蔽槽位造成的空缺。 |
| `errors`、`last_error` | 本核被点名报错的次数和最近一次时间。仅凭随组回退无法认定本核出错。 |
| `group_backoffs`、`total_backoff` | 崩溃或异常恢复时本核随组调高 CO 的次数，以及本核历次调高 CO 的累计档数。 |
| `steps` | 按时间列出每次实际调高 CO 的记录，包括续跑前保留的历史。每条含 `time`、`test`、`round`、`kind`（`core_error`、`crash` 或 `crash_recovery`）、`from` 和 `to`。异常恢复的轮次为 0。 |

可用 `test.events` 核对事件。同一事件可能同时出现在汇总和多个核心的回退记录中，只计一次。

**电压对齐 · `measurement.alignment_chart`**

仅当 `align` 完成且至少有一组有效的前后配对测量时提供对比数据，其余情况为 `null`。数据包含起始 CO `start_co`、对齐容差 `tolerance_mv` 和 `ccds` 数组。

| 字段 | 含义 |
| --- | --- |
| `ccd`、`reference_core`、`aligned`、`non_reference_cores` | CCD 编号、参考核、已对齐核心数和非参考核总数。 |
| `peak_before_mhz`、`peak_after_mhz`、`mean_gain_mhz` | 对齐前后的峰值频率和平均频率变化，仅统计前后测量均有效的核心。 |
| `mean_abs_before_mv`、`mean_abs_after_mv` | 相对参考核的平均绝对偏差，仅统计前后偏差均有效的非参考核。 |
| `cores` | 各核心的 `core`、`co` 和布尔标记 `reference`、`stopped`、`aligned`。 |
| `before_mhz`、`after_mhz`、`gain_mhz`、`before_v`、`after_v` | 对齐前后的频率、频率变化和实际用于对齐的电压（V）。`start_co` 为负值时，对齐前的数据来自 CO 0 下的默认电压测量，否则在 `start_co` 下测得。 |
| `before_mv`、`after_mv` | 同频下相对本 CCD 参考核的有符号电压偏差（mV）。参考核自身的偏差为 `null`。 |
| `status`、`note` | 状态码（`error_stop`、`reference`、`unavailable`、`aligned`、`below_target` 或 `above_target`）和本地化说明。 |

两组逐核数据都包含 CCD 内排名。`rank` 为数字排名，`rank_label` 将前两名均显示为 `#1`，之后从 `#3` 起显示。`medal` 为 `gold`、`silver` 或 `null`。缺失的排名为 `null`。是否修正 CO 应结合 `measurement.cores` 中的 `align_state` 判断，不能仅凭图表中的偏差再次降低 CO。

**参数：**

- `id`（string，可选）：`start_test`、`start_measure`、`start_align` 或 `start_htfmax` 返回的 ID。省略时返回最新结果。软件只保留本次启动后最近 10 份结果

## 测试和测量

### `start_test`

**可能影响系统**

开始 y-cruncher 压力测试并立即返回 ID，用 `get_test_result` 查看进度。CO 不稳定时可能死机。

**参数：**

- `mode`（string）：单项测试 BKT、BBP、SFTv4、SNT、SVT、FFTv4、N63 或 VT3；YC018（Pi 基准）；SEQ（逐项测试）；COMBO（混合测试）
- `seconds`（integer，可选）：每轮秒数，1 到 3600。不适用于 SEQ 和 YC018
- `rounds`（integer，可选）：轮数，1 到 1000。不适用于 SEQ
- `scope`（string，可选）：all（默认）、ccd、each_ccd 或 custom
- `ccd`（integer，可选）：`scope` 为 ccd 时的 CCD 编号，从 0 开始
- `cores`（integer[]，可选）：`scope` 为 custom 时的物理核心
- `auto_adjust`（boolean，可选）：true（默认）表示由软件调高出错核心的 CO 并重跑；false 表示首次报错就停止，不改 CO
- `steps`（object[]，可选）：SEQ 的 2 到 6 个步骤，不填则使用软件中保存的计划
  - `test`（string）：测试名称，单项测试之一
  - `rounds`（integer，可选）：轮数，1 到 1000
  - `seconds`（integer，可选）：每轮秒数，1 到 3600
- `tests`（string[]，可选）：COMBO 的至少 2 个测试，不填则使用软件中保存的计划

### `start_measure`

在单核负载下测量每个核心的频率、有效频率和电压，立即返回 ID，用 `get_test_result` 读取结果。做过电压对齐后，结果还包括 `align_state` 和 `align_delta_mv`。不修改任何设置。

**参数：** 无

### `start_align`

**可能影响系统**

启动电压对齐，立即返回 `id` 和最长用时 `max_seconds`。程序先将每个启用核心的 CO 设为 `start_co`，再自动降低 CO，幅度常常超过 5 档。期间请保持电脑空闲。对齐过程中可能死机，对齐后的 CO 仍需做稳定性测试。

当 `measurement.outcome` 为 `done` 时，逐个检查启用核心的 `align_state`。每个 CCD 分别统计 `high` 和 `low` 的合计数量，已达 `co_min` 的核心也要计入。若达到该 CCD 启用核心的一半，CPU Skill 会先提示用户关闭高负载程序，按原起始 CO 重新对齐，再考虑逐核修正。

**参数：**

- `start_co`（integer）：所有核心的起始 CO，-30 到 30。0 为保守，-10 为中等，-20 追求最低电压

### `start_htfmax`

**可能影响系统**

用 4 分钟内逐渐升高的负载给 CPU 加热，记录频率上限随温度下降的情况，最长 6 分钟。立即返回 `id`，用 `get_test_result` 查询。`measurement.htfmax` 中有开始限频的温度 `onset_c`（未观察到限频时为 null）和各温度下的频率上限。不修改任何设置，但 CO 不稳定时可能死机。主软件 4.1.0 需保持窗口可见，4.1.1 起收到托盘后仍会采样。

**参数：** 无

### `stop_test`

停止正在运行的测试、测量、HTFmax 测试或电压对齐，包括用户自己启动的。停止用户启动的任务前要先询问，`get_status` 中的 `running.source` 会说明由谁启动。

**参数：** 无

## CPU 调参

以下四个工具返回 `written: false` 时，表示设置已生效，无需重复写入。`verified` 为 false 时，先用 `get_tuning` 和 `get_log` 核对，再决定下一步。

### `apply_co`

**可能影响系统**

写入所列核心的 CO，其他核心不变。每个核心的 CO 每次最多降低 5 档。实测电压差 `align_delta_mv` 的单位是 mV。每项都必须填 `core` 和 `co`，即使值为 0 也不能省略。睡眠唤醒或重启后，用 `get_tuning` 重新核对。

**参数：**

- `cores`（object[]）：要修改的核心
  - `core`（integer）：物理核心编号，与软件显示一致，从 0 开始
  - `co`（integer）：新的 CO 值，数值越低，电压越低

### `apply_pbo`

**可能影响系统**

只写入指定的 PBO 限制，上限见 `get_tuning` 的 `limits.pbo_ceiling`。主软件 4.1.2 起，请求了不支持的参数时返回 `unsupported`，写入前读不到请求项时返回 `read_failed`。这两种情况都不会写入任何参数。

工具返回结果时，`written` 表示是否尝试过写入。主软件 4.1.2 起，`verification` 只列出请求项，每项包含请求值 `requested`、回读值 `actual`（可能为 `null`）、SMU 命令状态 `command`（原值已相同时为 `null`）和结果 `result`。结果分为 `matched`（匹配）、`mismatch`（不匹配）、`unavailable`（无法验证）和 `command_failed`（命令失败）。当前实际值见 `pbo`，读取状态见 `pbo_status`。

只有所有请求项都匹配、命令执行和 CPPC 恢复都成功，才会返回 `verified: true`。`failed` 列出失败的参数名，CPPC 恢复失败时还会包含 `cppc_max_perf_restore`。旧版本在回读缺失或不符时仍可能返回 `verified: true`。请将每个请求值与 `pbo` 及重新调用 `get_tuning` 取得的读数逐项核对。不要为了让读数匹配而重复写入。

对于 PPT、TDC 和 EDC，还要核对 `get_monitor` 的最新有效读数或下一次测试的 `test.stats` 中对应的上限。请分别说明哪些值不匹配、哪些值无法读取。仅凭 `null` 无法判断 BIOS 是否锁定了该项。

**参数：**

- `fmax`（integer，可选）：Fmax，单位 MHz，25 的倍数。请求修改前先检查 `pbo.fmax` 和 `limits.pbo_ceiling.fmax`。
- `ppt`（integer，可选）：PPT，单位 W
- `edc`（integer，可选）：EDC，单位 A
- `tdc`（integer，可选）：TDC，单位 A
- `scalar`（integer，可选）：PBO Scalar，1 到 10

### `apply_cs`

**可能影响系统**

写入 Ryzen 9000 的指定 Curve Shaper 格子，其他格子不变。每格每次最多降低 5。每项都必须填 `band`、`temp` 和 `value`，即使值为 0 也不能省略。

**参数：**

- `cells`（object[]）：要修改的格子
  - `band`（string）：频率档，min、low、med、high 或 max
  - `temp`（string）：温度档，low、med 或 high
  - `value`（integer）：新的 Curve Shaper 值

### `limit_ccd`

**可能影响系统**

限制一个 CCD 或其中几个核心的最高频率，重启后失效，配合 `set_startup` 可长期生效，用时约 15 秒。填写 `cores` 时，其他核心保持原有限制；给某个核心更高的 `mhz` 就能放开它。`mhz` 为 0 时撤销 AI 设的限制，软件重启后也可以撤销。仅支持已开启 CPPC 的 Ryzen 7000 / 9000。用户自己设的限制不能修改。

**参数：**

- `ccd`（integer）：CCD 编号，从 0 开始
- `mhz`（integer）：上限，单位 MHz，3000 到 7000；填 0 撤销 AI 对整个 CCD 设的限制
- `cores`（integer[]，可选）：通常不填，限制针对整个 CCD。只有用户要求限制个别核心时，才填写该 CCD 的物理核心。不能用来处理测试报错的核心

## 内存

### `get_memory`

**只读**

返回内存条信息（颗粒厂商、容量、Rank、PMIC、温度）、EXPO / XMP 档位，以及每个可调项目的实时值、BIOS 值和目标值。颗粒版本（A-die 或 M-die）无法读取，需要询问用户。`dram_high_voltage` 为 limited 表示 BIOS 报告的 DRAM 电压上限为 1.43 V。

**参数：** 无

### `list_memory_presets`

**只读**

列出软件自带和用户保存的内存预设，包括频率、CL 和电压（mV）。`needs_high_voltage` 为 true 表示 DRAM 电压高于 1.43 V。

**参数：** 无

### `fill_memory`

在“内存超频”页填写目标值，只有用户能点击“写入 BIOS”。每次都从 BIOS 当前设置开始填写。请核对改动项 `changes`、取整项 `adjusted` 和跳过的项目 `not_filled`。填写被拒绝时，页面保留之前的目标值。台式机使用 `profile` 时，还会把 CPU VDDIO 填为 1.40 V。`needs_cpu_vddio` 为 true 表示台式机会以默认的 1.10 V CPU VDDIO 启动，很可能开不了机：在用户写入前，用 `values` 加上 Set APU VDDIO 重新填写，默认 1.40 V，最高 1.50 V。

**参数：**

- `profile`（integer，可选）：`get_memory` 返回的 EXPO / XMP 档位编号。`profile`、`preset` 和 `file` 只能填一个
- `preset`（string，可选）：`list_memory_presets` 返回的预设名称
- `file`（string，可选）：本软件或 memoryOC 的内存配置文件（.json）的完整路径
- `values`（object[]，可选）：单项数值，可单独使用，也可叠加在 `profile`、`preset` 或 `file` 之上。DRAM VDD / VDDQ 最高 1.43 V
  - `function`（string）：项目名称，与 `get_memory` 返回的完全一致，例如 "Set Tcl"
  - `value`（string）：数值，写法与 `get_memory` 显示的一致，例如 "30"、"1.35"（V）或 "6000"（MT/s）
- `confirm_high_voltage`（boolean，可选）：仅在用户接受高于 1.43 V 的 DRAM 电压后填 true，用于主板报告高压受限时的预设，或来自文件的配置

## 配置和软件设置

调用 `save_profile` 或 `load_profile` 时，`co`、`pbo` 和 `cs` 中至少一项应设为 `true`。

### `save_profile`

**可能影响系统**

把 CPU 当前的参数保存为软件配置，覆盖已保存的值，并返回保存的内容。开机应用会写入这些值。只能在用户同意后保存通过稳定性测试的值。

主软件 4.1.2 起，保存 PBO 时会跳过不支持的参数，无可保存项时返回 `unsupported`。任一支持项无法读取时，返回 `read_failed`，所选配置均保持原样。请检查 `get_tuning` 和 `get_log`。仅凭 Fmax 为 `null` 无法确定失败原因。开启开机应用前，请确认保存的值与通过测试的参数一致。

**参数：**

- `co`（boolean，可选）：保存 CO
- `pbo`（boolean，可选）：保存 Fmax、PPT、EDC 和 TDC，不保存 Scalar
- `cs`（boolean，可选）：保存 Curve Shaper

### `load_profile`

把已保存的值载入软件界面并返回，不写入 CPU。写入请使用 `apply_co`、`apply_pbo` 和 `apply_cs`。null 表示没有保存过。

**参数：**

- `co`（boolean，可选）：载入 CO
- `pbo`（boolean，可选）：载入 Fmax、PPT、EDC 和 TDC
- `cs`（boolean，可选）：载入 Curve Shaper

### `set_startup`

**可能影响系统**

设置登录 Windows 后自动应用的内容，未指定的开关保持不变。将返回的 `saved` 与测试通过的参数核对。更改任一开关前都要先询问用户。主软件 4.1.1 起，软件运行且 `apply_pbo` 打开时，空闲状态下睡眠后唤醒，软件也可重新应用被重置的 CO、Curve Shaper 和 PBO。

**参数：**

- `apply_pbo`（boolean，可选）：开机写入已保存的 CO、Curve Shaper 和 PBO，需要先保存 CO
- `limit_ccds`（boolean，可选）：开机写入当前生效的 CCD 频率限制

### `set_options`

修改软件设置并立即保存，不填的项目不变。请先询问用户。专家模式和 MCP 控制只能由用户切换。

**参数：**

- `co_backoff_step`（integer，可选）：`auto_adjust` 测试报错和死机恢复时 CO 调高的步进，1 到 5
- `confirm_exit`（boolean，可选）：退出前确认
- `close_to_tray`（boolean，可选）：关闭窗口时收到托盘。窗口隐藏时暂停采样，主软件 4.1.1 起运行测试或测量时除外
- `hide_at_startup`（boolean，可选）：登录 Windows 自动启动时留在托盘
- `check_updates`（boolean，可选）：启动时检查更新

### `export`

写出文件并返回路径，不覆盖已有文件。

**参数：**

- `what`（string）：memory 表示把“内存超频”页的目标值导出为配置文件，之后也会出现在 `list_memory_presets` 中；spd 表示导出内存条的完整 SPD 报告（文本）
