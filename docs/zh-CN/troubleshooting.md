# 故障排查

[English](../troubleshooting.md) | **简体中文**

## `not_connected` 或 `not_allowed`

软件可能尚未就绪，或“MCP 控制”已关闭。只有你能打开这个开关。请依次检查以下几项。

1. 软件已打开并完成启动。
2. “设置 → MCP 控制”已打开。
3. 软件与 Agent 使用同一个 Windows 用户。

## `protocol_mismatch`

软件与 MCP Server 的版本不匹配，提示中会说明该更新哪一个。更新本项目见[更新](installation.md#更新)。

## `busy` 或 `interrupted_test`

查看 `get_status` 中的 `blocked_by` 和 `running`。等待当前任务结束，或处理软件弹窗。如果有 `interrupted_test`，先决定如何[处理中断的测试](usage.md#死机或重启后继续)，再让 AI 测试或写入。

## `connection_lost`、`timeout` 或 `invalid_reply`

AI 未收到有效回复。写入可能已经生效，测试也可能仍在运行。先调用 `get_status`。重试前，CPU 设置用 `get_tuning` 核对，内存目标值用 `get_memory` 核对，测试或测量用原任务 ID 调用 `get_test_result`。没有 ID 时，先查 `running`、`last_id` 和 `get_log`。

## Agent 中看不到工具

1. 添加 MCP Server 后，重新打开 Agent。
2. 确认 MCP 配置中的路径指向 `RyzenPboStudio.Mcp.exe`，并且文件夹没有移动过。

## 读数是旧的，或测试没有统计数据

如果 `get_monitor` 返回 `stale: true`，请从托盘打开窗口，等待数据刷新。主软件 4.1.0 测试时需保持窗口可见。4.1.1 起，测试和测量期间收到托盘后仍会采样。

`test.stats` 会跳过负载开始后的 20 秒，只计入满载样本。`seconds` 是首末有效样本的时间间隔。测试太短时可能没有此项统计。

## 睡眠或休眠后

主软件 4.1.1 起，手动睡眠或休眠会停止正在运行的测试或测量。`stopped` 表示任务未完成。唤醒后先用 `get_status` 和 `get_tuning` 核对当前参数与原计划是否一致，再重新测试。

## PPT / TDC / EDC 写入后没有变化

逐项核对 `pbo` 和请求值，再查看 `get_tuning` 和 `get_log`。主软件 4.1.2 起，可从 `verification` 区分命令失败、回读不符和无法验证。读数缺失时查看 `pbo_status`。仅凭回读不符无法判定 BIOS 锁定或其他软件冲突。请勿为使读数匹配而重复写入。

## 内存目标值没有变化

`fill_memory` 失败时，页面可能仍显示之前的目标值。此时请勿写入。先查看报错，用 `get_memory` 核对目标值和原计划。填写成功后，和 AI 一起核对 `changes`、`adjusted`、`not_filled` 和 `needs_cpu_vddio`，再决定是否写入。

## 修改内存后无法开机

1. 等满 10 分钟。部分主板会重启几次，然后恢复默认设置。
2. 仍然黑屏时，关机，拔掉电源线，清除 CMOS。
3. 此时 BIOS 已恢复默认，请重新设置 PBO、风扇和启动项。
4. 让 AI 用更保守的参数继续。
