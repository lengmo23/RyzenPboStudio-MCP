# Troubleshooting

**English** | [简体中文](zh-CN/troubleshooting.md)

## `not_connected` or `not_allowed`

The app may be unavailable or MCP control may be off. Only you can enable it. Check the following.

1. The program is open and has finished starting.
2. **Settings → MCP control** is on.
3. The program and your agent run under the same Windows user.

## `protocol_mismatch`

The program and the MCP server do not match. The message says which one to update. To update this project, see [Updating](installation.md#updating).

## `busy` or `interrupted_test`

Check `get_status` for `blocked_by` and `running`. Wait for an active task or respond to the app dialog. If `interrupted_test` is present, decide how to [handle the interrupted test](usage.md#continue-after-a-crash-or-restart) before asking the agent to test or write again.

## `connection_lost`, `timeout` or `invalid_reply`

The agent did not get a usable reply. A write may have taken effect and a test can keep running. Call `get_status` first. Before retrying, check CPU settings with `get_tuning`, memory targets with `get_memory`, or the task ID with `get_test_result`. If the ID is unavailable, check `running`, `last_id` and `get_log`.

## The agent does not list the tools

1. Restart the agent after adding the MCP server.
2. Check that the path in the MCP configuration points to `RyzenPboStudio.Mcp.exe`, and that the folder has not been moved.

## Readings are old, or a test has no statistics

If `get_monitor` shows `stale: true`, bring the window back from the tray and wait for a new sample. On 4.1.0, keep it visible during tests. From 4.1.1, sampling continues in the tray during tests and measurements.

`test.stats` skips the first 20 seconds of load and uses only qualifying samples. `seconds` spans the first and last such samples. A short run may have no such statistics.

## After sleep or hibernation

From 4.1.1, manual sleep or hibernation stops a running test or measurement. A `stopped` result is incomplete. After waking, use `get_status` and `get_tuning` to check the actual settings against the plan before restarting the test.

## PPT / TDC / EDC stay at the old value

Compare `pbo` with each requested value, then check `get_tuning` and `get_log`. In 4.1.2 and later, `verification` shows whether the command failed, the reading differed or the app could not verify it. Check `pbo_status` for missing readings. A mismatch alone cannot establish a BIOS lock or a conflict with another app. Do not repeat the write to force a match.

## Memory targets did not change

If `fill_memory` failed, the page can still show earlier targets. Do not write those values. Review the error, then check `get_memory` and compare the targets with your plan. After a successful fill, review `changes`, `adjusted`, `not_filled` and `needs_cpu_vddio` with the agent before writing.

## The PC does not boot after a memory change

1. Wait a full 10 minutes. Some motherboards restart several times and then restore the default settings.
2. If the screen is still black, turn the PC off, unplug it and clear the CMOS.
3. Your BIOS settings are now back to default. Set PBO, fans and boot options again.
4. Ask the agent to continue with more conservative settings.
