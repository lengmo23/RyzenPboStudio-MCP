# 故障排查

[English](../troubleshooting.md) | **简体中文**

## `not_connected`

MCP Server 连不上 AMD Ryzen PBO Studio。请依次检查：

1. 软件已打开并完成启动。
2. “设置 → MCP 控制”已打开。
3. 软件与 Agent 使用同一个 Windows 用户。

## `protocol_mismatch`

软件与 MCP Server 的版本不匹配，提示中会说明该更新哪一个。更新本项目见[更新](installation.md#更新)。

## `connection_lost` 或 `timeout`

软件断开了连接，或没有及时回复，写入可能已生效，也可能没有。让 AI 先查看 `get_status` 和 `get_tuning`，再决定是否重试。

## Agent 中看不到工具

1. 添加 MCP Server 后，重新打开 Agent。
2. 确认 MCP 配置中的路径指向 `RyzenPboStudio.Mcp.exe`，并且文件夹没有移动过。

## 读数是旧的，或测试没有统计数据

软件窗口收到托盘后会停止采集数据。请打开窗口，测试期间保持打开。

## PPT / TDC / EDC 写入后没有变化

BIOS 锁定了功耗限制。在 BIOS 中把 PBO 设为 **Enabled** 或 **Advanced** 后重试。BIOS 中没有 PBO 选项时，说明主板不支持。

## 修改内存后无法开机

1. 等满 10 分钟。部分主板会重启几次，然后恢复默认设置。
2. 仍然黑屏时，关机，拔掉电源线，清除 CMOS。
3. 此时 BIOS 已恢复默认，请重新设置 PBO、风扇和启动项。
4. 让 AI 用更保守的参数继续。
