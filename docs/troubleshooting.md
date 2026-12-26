# Troubleshooting

**English** | [简体中文](zh-CN/troubleshooting.md)

## `not_connected`

The MCP server cannot reach AMD Ryzen PBO Studio. Check that:

1. The program is open and has finished starting.
2. **Settings → MCP control** is on.
3. The program and your agent run under the same Windows user.

## `protocol_mismatch`

The program and the MCP server do not match. The message says which one to update. To update this project, see [Updating](installation.md#updating).

## `connection_lost` or `timeout`

The program closed the connection or did not reply in time, so a write may or may not have taken effect. Ask the agent to check `get_status` and `get_tuning` before it tries again.

## The agent does not list the tools

1. Restart the agent after adding the MCP server.
2. Check that the path in the MCP configuration points to `RyzenPboStudio.Mcp.exe`, and that the folder has not been moved.

## Readings are old, or a test has no statistics

The program stops collecting data while its window is hidden in the tray. Open the window and keep it open during tests.

## PPT / TDC / EDC stay at the old value

The BIOS has locked the power limits. Set PBO to **Enabled** or **Advanced** in the BIOS, then try again. If the BIOS has no PBO option, the motherboard does not support it.

## The PC does not boot after a memory change

1. Wait a full 10 minutes. Some motherboards restart several times and then restore the default settings.
2. If the screen is still black, turn the PC off, unplug it and clear the CMOS.
3. Your BIOS settings are now back to default. Set PBO, fans and boot options again.
4. Ask the agent to continue with more conservative settings.
