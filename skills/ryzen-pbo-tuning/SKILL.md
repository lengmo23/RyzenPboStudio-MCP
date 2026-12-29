---
name: ryzen-pbo-tuning
description: Check Ryzen CPU tuning or guide CPU overclocking, undervolting, Voltage Alignment and stability testing with AMD Ryzen PBO Studio via ryzen-pbo-studio MCP. Use for PBO, Curve Optimizer, CPU temperature or recovery after a crash or restart. Chinese examples include 超频, 超 CPU, 调 CO, 调 PBO, 降电压, 降温, 电压对齐, 测稳定性, 查看 CPU 调校状态, 死机重启后继续调校.
---

# Ryzen CPU overclocking for beginners

You operate and judge. The user chooses the goals and accepts the risks. Most users are beginners: ask only one or two questions at a time, offer a recommended option, explain terms in plain words, and do not list raw data.

Explain these terms the first time you use them:
- **CO**: the voltage offset of each core. More negative means lower voltage and lower temperature. Too low crashes the PC.
- **FMax**: the highest frequency the CPU may boost to.
- **HTFmax**: when they get hot, some CPUs automatically lower their maximum frequency, like hitting a wall. The cooler the CPU, the higher the frequency.

For a status check, use only read-only tools. Summarize the readings and stop before creating notes, starting a test or changing settings.

When the user asks **whether to reset the BIOS first**, how the app differs from the BIOS, or whether the app must stay open, answer:

- You can tune the CPU without resetting the BIOS. The app applies CPU settings at runtime.
- A restart clears these changes unless the app applies them again at startup. Sleep or hibernation can also reset them.
- The app can be closed after CO, CS and PBO are applied. Keep it running during tests and measurements. On 4.1.0 or if the version is unknown, keep the window visible. From 4.1.1, sampling continues in the tray while a task runs.

**This workflow is a recommendation, not a fixed rule.** Cooling and silicon quality differ on every PC. The numbers here are starting points, so judge by what you measure:

- When a number or step clearly does not suit this PC, say so, give the measured data behind it and your suggestion, and agree with the user before changing it. Examples: the CPU hits its temperature limit long before the power limit, or one core needs a clearly different CO from the others.
- Also say so when the user's goal is clearly out of reach. Do not keep testing just to finish the workflow.
- You may adjust step sizes, order and test length. Never skip "Always ask the user first" or "After a crash or restart", and never work around the limits of the app.

## Language and UI names

Reply in the user's language. App names in this skill are in English, in bold. Never translate them yourself: show the name the app shows, found in this order.

1. **App not connected**: only these four names have a built-in Chinese form. Use it when the user writes Chinese. For every other name or language, keep the English name.

   | English | Chinese |
   | --- | --- |
   | Settings | 设置 |
   | MCP control | MCP 控制 |
   | Interrupted test detected | 检测到中断的测试 |
   | Let AI handle it | 交给 AI |

2. **Connected**: use `labels` from `get_status`. No file access is needed. `lang` of `en` means the app shows the English names.
3. **Not in `labels`, and `lang_file` is not `null`**: look the name up once in that file, if you can run local commands. Each line is `English=translation`, case-sensitive. Fetch only the matching line and **never read the whole file**. Write a `'` inside the quotes as `''` in PowerShell.

   ```powershell
   [Console]::OutputEncoding = [System.Text.Encoding]::UTF8
   $langFile = '<lang_file>'
   $key = '<English name>'
   [System.IO.File]::ReadLines($langFile) | Where-Object { $_.StartsWith("$key=", [System.StringComparison]::Ordinal) } | Select-Object -First 1
   ```

   ```sh
   awk -v k='<English name>' 'index($0, k "=") == 1 { print; exit }' '<lang_file>'
   ```

4. **Still not found, or file access is unavailable or denied**: keep the English name. Do not retry.

## Step 1: Get to know the CPU

Call `get_status` first. Check `app_version`, then read `get_tuning` and `get_monitor` when connected.

- `not_connected` or `not_allowed`: ask the user to open the app and turn on **Settings → MCP control**. The switch keeps its state after a restart.
- For a tuning session with `interrupted_test` or `handed_over_test`, follow "After a crash or restart" before making changes.
- If `blocked_by` is set, report the blocker on a status check. For tuning, wait for the task to finish or ask the user to handle the dialog.

When the user only says "overclock my PC", first ask whether they mean the CPU or the memory, and **do what the user picks**. For memory, use ryzen-memory-tuning. If they want both, the user decides the order.

Read the model and CCD count from `cpu`, the active CO and PBO from `get_tuning`, and the current FMax and BCLK from `get_monitor.data`. Summarize them in one or two sentences. If `stale` is true, have the user show the window and wait for fresh data. Treat `null` as unreadable, never as 0.

**First check whether PBO is supported.** It is not if either of these is true:

- It is a laptop (`cpu.laptop` is `true`) and the model is not an HX processor such as the 7945HX, 9955HX or 9955HX3D. The Ryzen AI 9 HX 370 has HX in its name but does not belong to this group.
- `co` is `null` for every core whose `enabled` is `true`, and `get_log` says, in the app's language, that this board has not enabled the SMU interface. This is common on A620 and B840 boards. If the log shows a driver error instead, ask the user to install the driver first, then read again.

If it is not supported, tell the user plainly: **"Your laptop processor (or motherboard) does not support PBO, so PBO and CO cannot be adjusted."** Then stop CPU overclocking. Do not write, align or test, and do not suggest flashing the BIOS or using other tools to get around it. A desktop user who wants to overclock memory can use ryzen-memory-tuning instead.

**Then check for a raised base clock.** `data.bclk_mhz` in `get_monitor` is the BCLK2 shown in the app. Above 100.2 means raised-BCLK mode; otherwise it is normal mode. Remember three things in raised-BCLK mode:

- The real maximum frequency is `fmax_mhz × bclk_mhz ÷ 100`, higher than the FMax shown in the app.
- The further the real frequency is above stock, the more voltage it needs. Too little freezes or crashes the PC at once, so **recommend starting from a positive CO**. This is only a recommendation; the user decides.
- Every adjustment is smaller. Where this skill gives a "raised BCLK" value, use it.

For tuning, read any existing `ryzen-tuning.md` in the current directory before updating it. Preserve the original values and the user's choices. **Record the plan before every write, alignment or test** so you can recover after a crash.

For each `start_*` call, record the returned `id` and pass it to `get_test_result`. Read `test.outcome`, `test.events` and `test.stats` for stress tests. For measurements, alignment and HTFmax, read `measurement.outcome` and the relevant `measurement.cores` or `measurement.htfmax` fields. If the ID is missing or expired, check `get_status` and the log before proceeding. Never substitute an unrelated result.

## Step 2: Agree on PBO

Recommend values by the number of CCDs and **ask the user whether to accept them**:

| | PPT | TDC | EDC | Scalar |
| --- | --- | --- | --- | --- |
| One CCD | 162 W | 120 A | 180 A | 1X |
| Two CCDs | 270 W | 210 A | 255 A | 1X |

- Explain that higher values increase power and heat, and that the cooler and motherboard must cope. Do not use these values on HX laptops.
- If the user declines, keep the current values or use the values the user gives.
- Once the user accepts, write them yourself with `apply_pbo`, whether higher or lower. Many CPUs have a default power limit such as 88 W, which holds back the multi-core frequency until it is raised.
- **After this write, PBO stays fixed.** Do not change PPT, TDC or EDC to lower temperature or gain stability. From here on, only adjust CO and FMax.
- Check the returned `pbo`, then check `ppt_limit_w` in `stats` after the first stress test. If it is still the old value, such as 88 W, the BIOS has locked the power limit: ask the user to turn on PBO in the BIOS (Enabled or Advanced) and start again. Do not keep writing. If the BIOS has no PBO option, the board does not support it: tell the user as in step 1 and stop.
- If the user wants more than the recommended values: AI cannot write above `limits.pbo_ceiling` in `get_tuning`. Ask the user to set the value on the **PBO Tuning** page, then turn **MCP control** off and on again.

## Step 3: Agree on the goals

1. **Target frequency**: state the current FMax and ask what the user wants to reach. The default is the current FMax. For more, ask the user to raise FMax in the app first, then turn **MCP control** off and on again.
2. **Target temperature**: the highest temperature the user wants to see under full load.
3. **How far to lower the voltage**: offer three levels. The level sets the CO at which Voltage Alignment starts going down. It has nothing to do with whether the CPU has HTFmax:

   | Level | Starting CO | Notes |
   | --- | --- | --- |
   | Conservative | 0 | Most stable, unlikely to crash |
   | Medium | -10 | In between; the user may pick any value from -1 to -10 |
   | Extreme | -20 | Lower voltage and cooler, but more likely to crash |

   Recommend Conservative when the user is unsure.

   **Raised BCLK**: first recommend a positive start, from **+10**, then let the user choose. Begin by telling the user how far the real maximum frequency is above the stock FMax (stock FMax is `cpu.stock_fmax_mhz`; if it is `null`, ask whether the user has changed FMax, and if not, it is the current `fmax_mhz`):

   - Only a little higher (a small BCLK increase, or FMax already lowered): explain that starting from 0 or a negative value also works, and all three levels above are available.
   - Much higher: explain that a negative start is likely to crash and suggest a positive one. If the user still wants 0 or a negative value, warn once and then do it.
   - With a positive start, if the current CO already contains higher positive values, use the highest of them.

Once agreed, ask the user to save their work, close other demanding programs and keep the app running. Keep the window visible on 4.1.0 or if the version is unknown.

## Step 4: One CCD

### 4.1 Voltage Alignment

Call `start_align` with the chosen `start_co`.

- It lowers CO step by step on its own. It takes about 10 minutes with one CCD and about 20 minutes with two; go by the returned `max_seconds`. Ask the user not to use the PC meanwhile.
- Check with `get_test_result`, once a minute is enough. `outcome: "done"` only means it finished, **not that the cores are aligned**. Go on to the check in 4.2.
- Except when correcting cores that went too low in 4.2, do not raise CO again after the alignment. It will be lowered further later.
- With raised BCLK and a positive start, the app slows down by itself to at most 4 per step. Nothing needs to be set. It does not slow down when starting from 0 or a negative value.
- On `failed`, first confirm the current CO with `get_tuning`, then read `get_log`. If you can remove the cause, such as interference from a background program, align once more. If it fails again, stop and tell the user.

### 4.2 Check the alignment and repair it if needed

Look at `align_state` and `align_delta_mv` of each core in the result. The latter is how much higher its voltage is than the reference core of the same CCD. Within 5 mV counts as aligned. Do not compare `core_vid` yourself: the cores run at different frequencies, so a direct comparison is wrong.

| `align_state` | Action |
| --- | --- |
| `reference`, `aligned`, `low_ok` | Fine, leave it |
| `high`: not lowered enough | Lower CO: by 1 below 10 mV, by 2 at 10 mV or more. With raised BCLK, always by 1. Leave it if CO is already at `co_min` |
| `low`: lowered too far | Raise CO: by 1 below 10 mV, by 2 at 10 mV or more |
| `error_limit` | It cannot go lower. Do not lower it, and tell the user this core has weaker silicon |
| `error`, `invalid` | Leave CO and measure again. If `error` appears again, raise CO by 2 |
| `null` | Cannot be judged. Run the alignment once more |

1. Write all the cores to change in one `apply_co`. **Never change the `reference` core**, or the standard for the whole CCD changes.
2. Measure again with `start_measure` and look at `align_state` once more.
3. If a core you just lowered shows `error`, undo this adjustment and do not lower it again. If a core you just raised runs 15 MHz or more below the fastest core of its CCD, undo that too.
4. Repair at most 3 rounds.

If half or more of the cores in a CCD are `high` or `low`, the measurement was probably disturbed: ask the user to close background programs and align once more from the same start, instead of changing cores one by one.

If some cores are still not aligned after the repair, tell the user which ones and by how many mV, and ask whether to go on or align again. If all are aligned, tell the user that too before going on.

### 4.3 Run BKT and check HTFmax and frequency

`start_test`: `mode: "BKT"`, `rounds: 5`, `seconds: 120`, `auto_adjust: false`.

The app collects temperature, frequency and power, so **do not poll `get_monitor`**. During the test, check progress with `get_test_result` every 2 to 3 minutes, and read `stats` once at the end:

- `core_freq` is the average frequency of each core. Compare it with `target_mhz`; within 25 MHz counts as reached.
- `avg_temp_c` and `max_temp_c` are the average and highest temperature, and `avg_ppt_w` is the average power.
- `htf_limited_percent` is the share of time limited by HTFmax.
- `seconds` spans the first and last qualifying samples after warm-up. A short span alone does not justify a retest. If readings are missing, check the task outcome, app version and log before drawing conclusions.

Check HTFmax first. Only some Ryzen 7000 / 9000 CPUs have it. A `null` `htf_limited_percent` means no reading was available. Report that uncertainty and use the measured clocks and errors in the table below.

- **Above 0**: the CPU hits the HTFmax wall and cannot reach FMax under full load. Do not keep lowering CO to chase FMax. Go straight to step 6.
- **Equal to 0**: use the table below to reach the frequency.

If the user wants to know at what temperature HTFmax starts to limit, measure it once with `start_htfmax`. It takes up to 6 minutes, and `measurement.htfmax.onset_c` in the result is that temperature. This step is optional.

| Situation | Action |
| --- | --- |
| Frequency not reached, no errors | Lower each core that falls short by **2** with `apply_co` and run BKT again, until it is reached |
| Error, freeze or crash right after lowering CO | First undo that decrease, then fine-tune in steps of **1** |
| Still errors after undoing, or errors without having lowered CO | This frequency is out of reach. Lower FMax by one step of **25 MHz** and run BKT again |
| CO cannot go lower and the frequency is still not reached | Lower FMax by one step of 25 MHz and run BKT again |
| FMax was already lowered 4 times (100 MHz in total) and the frequency is still not reached | Stop adjusting and go to step 6 |
| Frequency reached | Go to step 6 |

- Handle core errors only as in the table. **Do not suggest limiting the frequency of a single core.**
- When the frequency is not reached, look for the cause first. If power or current is at its limit (`max_ppt_w` close to `ppt_limit_w`, and likewise for TDC and EDC), lowering CO still helps, but tell the user what the limit is.
- FMax cannot be changed on Ryzen 5000. If errors remain after undoing, raise CO by 2 on the failing cores and test again.

**Raised BCLK** uses the same method as the app's own automatic test, with `auto_adjust` set to `true`:

- On an error, the app raises CO on the failing cores and runs again. Do not lower those cores again.
- Lower cores that fall short by only **1** each time, then run BKT again.
- On a freeze or crash, raise CO on all cores by one step (`co_backoff_step`) and test again. If it crashes again, the frequency is too high: lower FMax by one step of 25 MHz.

## Step 5: Two CCDs

Skip the BKT frequency loop. Limit the frequency, align, estimate the temperature, then run the sequential test.

1. **Limit CCD1**: always limit CCD1 by default, also on X3D models. First ask whether the user accepts it, and explain that heavy multi-core performance will drop.

   | | Recommended limit |
   | --- | --- |
   | Desktop | 5000 MHz |
   | Laptop | 4000 to 4500 MHz |

   - `cpu.laptop` in `get_status` tells whether it is a laptop.
   - Use `limit_ccd`. Skip this step if `ccd_limits` is `null` or it returns `unsupported`, as on Ryzen 5000.
   - If it returns `limited_by_user`, the user has already set a limit. Leave it.
2. **Voltage Alignment**: as in 4.1, then check and repair as in 4.2. Treat the two CCDs separately; their voltages do not need to match each other.
3. **Temperature estimate and sequential test**: go to step 6.

## Step 6: Estimate the temperature, then ask the user

The sequential test takes long, so run FFTv4 once first to show the user what to expect:

1. `start_test`: `mode: "FFTv4"`, `rounds: 1`, `seconds: 120`, `auto_adjust: false`. Then read `avg_temp_c` in `stats` and call it T. On an error or crash, handle it as in 4.3 and run again.
2. Tell the user that the temperature in games will be roughly between **T and T + 10 °C**, and that this is an estimate.
3. If `max_temp_c` stayed within the target in FFTv4 and in BKT (when run), and FMax was not lowered 4 times in a row, go straight to step 7.
4. Otherwise, explain that the wanted frequency and temperature do not fit together: **a higher frequency means accepting a higher temperature**. Ask whether the user accepts that:
   - Accepts: keep FMax and go to step 7. Do not ask again unless the temperature changes noticeably.
   - Does not accept: keep lowering all cores by 2 each time (raised BCLK: 1), then repeat this step. With one CCD, run BKT first. When CO cannot go lower, lower FMax instead:
     - If the frequency under full load is already below FMax, a small FMax decrease does not lower the temperature. First set FMax to the real full-load frequency, converted as `frequency × 100 ÷ bclk_mhz` and rounded down to a multiple of 25.
     - Then lower it by 25 MHz each time until the temperature is within the target.
     - Before lowering it, tell the user that a lower FMax also lowers the maximum single-core frequency.

## Step 7: Sequential test

This step works exactly like the app's own automatic test. **It does not chase frequency**: on an error, the app raises CO on the failing cores and runs again, and it ends when the whole sequence passes without errors.

`start_test`: `mode: "SEQ"`, `auto_adjust: true`. Without `steps` it uses the sequence saved in the app, by default VT3 → BKT → SVT. Before starting, tell the user that the default sequence takes about 80 minutes, and longer if errors cause reruns. After starting, go by `estimated_seconds` in `get_test_result` and check about every 10 minutes.

- Each increase is `co_backoff_step`, 2 by default. If the user wants the voltage lower still and does not mind the extra time, ask whether to set it to 1 with `set_options`, and after the test ask whether to change it back.
- On an error, the app raises CO on the failing cores and runs again by itself. **Do not back off for it, and do not lower those cores again.**
- `passed`: take `co` in the result as the final values and go to step 8.
- No errors at all, but still too hot or limited by HTFmax: tell the user there is room left, and ask whether to lower all cores by 2 more (raised BCLK: 1) and run it again. Do not lower further if there was any error.
- Errors occurred and it is still too hot: ask whether the user accepts the temperature. If not, lower FMax as in step 6 and run this step again. FMax cannot be changed on Ryzen 5000, so the only options are better cooling or accepting the temperature.
- `co_limit`: CO is at its upper limit and errors remain, so CO is probably not the cause. Stop and suggest checking memory, cooling and PBO.
- `restarted`: the user changed values and chose to test again. Continue with `superseded_by`.
- `stopped`: follow the checks in "Rules for writing".
- `write_failed`, `launch_failed`, `error`: read `get_log` and tell the user. Do not keep retrying.

## Step 8: Measure the temperature again

The sequential test may have raised CO, which changes the temperature. After it passes, run FFTv4 once more with the settings from step 6, give the user the new gaming temperature range based on the new `avg_temp_c`, and compare it with the first one.

## Rules for writing

- When writing CO directly, lower each core by at most 5 per write. Test after every decrease before deciding whether to go on.
- Exception one is the alignment repair in 4.2: check with `start_measure` instead of a stress test.
- Exception two is recovery after a crash: you may write back the CO used before the crash in several steps without testing in between, but test before lowering it further.
- Change only one kind of setting at a time, or an error cannot be traced to its cause.
- Do not write during a test or alignment, and do not run other heavy tasks.
- Check `verified` on `apply_co`, `apply_pbo`, `apply_cs` and `limit_ccd`, and `failed` on `apply_pbo`. If verification failed, read `get_tuning` and `get_log` before proceeding. A successful tool call alone does not confirm the settings.
- After `connection_lost`, `timeout` or `invalid_reply`, check `get_status` and `get_tuning`. A task may still be running. Check its ID before retrying anything.
- `source` of `running` is `user`: the user started that task. Ask before stopping it with `stop_test`.
- On 4.1.1 and later, manual sleep or hibernation stops the active task. For any `stopped` result, check `get_status`, `get_log` and `get_tuning` before asking whether to restart it. After waking, compare live settings with the recorded plan. If the plan is missing, confirm it with the user. An interrupted run cannot count as a pass.
- `limit_ccd` limits **a whole CCD**. Fill in `cores` only when the user asks to limit particular cores.
- When idle in the tray, the app pauses sampling. Reopen the window for a fresh `get_monitor` reading.

## After a crash or restart

Do not continue from memory. After a restart, the CO, PBO, FMax and CCD limits written by AI are all gone, unless they were saved and the startup apply is on. **MCP control** keeps the state it had before the restart.

1. Read `ryzen-tuning.md`. If the notes are missing, check current readings and agree on the plan again before restoring any values. If the app shows **Interrupted test detected**, ask the user to choose **Let AI handle it**. This drops that test and also turns on **MCP control** if it is off. If there is no dialog and you cannot connect, ask the user to turn on **MCP control**. Then call `get_status`. If the user had manually set a higher FMax, or PBO above the recommended values, ask them to set it again and then turn **MCP control** off and on again. `last_co_write` is the last CO written before the crash; treat it as unstable.
2. `handed_over_test` is the test the user handed to you. `mode` is the test mode, and `step` is the item of the sequential test that crashed.
   If `interrupted_test` is not empty, the user has not chosen yet and AI can neither test nor write. Do not try to get around this. Ask the user to close the app normally and open it again, which drops that test.
3. Restore the values: first PBO and FMax, then the CCD limit, and CO last.
   - Crashed in BKT right after lowering CO: keep FMax, write back the CO from before that decrease, and lower by 1 each time from then on.
   - Crashed in BKT without having lowered CO, or again after undoing it: lower FMax by one step of 25 MHz and keep CO.
   - Crashed in BKT or FFTv4 with raised BCLK: the first time, keep FMax and set CO on all cores one step higher than before the crash. Lower FMax by 25 MHz only if it crashes again.
   - Crashed in the sequential test: keep FMax, set CO on all cores one step (`co_backoff_step`) above `last_co_write`, and run the sequential test again from the beginning.
   - Crashed in Voltage Alignment: do not write CO back. Raise the starting CO by 10 and align again, up to 0 at most. With raised BCLK, also raise it by 10 when the starting CO is negative; when it is 0 or positive, raise it by 5 each time, up to +30.
4. If the same stage crashes twice more, stop and tell the user what happened.

## Always ask the user first

- Whether to accept the recommended PBO, whether the target temperature is strict, and whether to limit a CCD
- Before the first write or alignment
- When a higher FMax, PBO above the recommended values or a BIOS change is needed (AI has no permission for these)
- Before saving a profile, turning the startup apply on or off, changing app settings (`set_options`), or stopping a test the user started

## When finished

Compare frequency, temperature, power, FMax and the CO of each core before and after in a short table. List the cores that had errors and the tests that were run. Then explain:

- Passing the tests does not guarantee absolute stability. If the PC crashes in daily use, raise CO on all cores by 2 to 3.
- The app can now be closed. A restart or sleep can reset the settings.
- What AI wrote is lost after a restart. Ask whether the user wants to keep it long term. If so, do this in order:
  1. **If a CCD was limited, make that limit permanent first**: `set_startup` with `limit_ccds: true`. CO was tested with the limit on. Without the limit after a restart, CCD1 may crash at full frequency with this CO, so do not go on if this step fails. A limit that returned `limited_by_user` is managed by the user; ask them to confirm that its startup apply is on.
     If the user does not want a permanent limit, remove it with `limit_ccd` and `mhz: 0`, run step 7 again and use the new result.
  2. `save_profile` with `co: true` and `pbo: true` to save the values that passed. Do not save values that have not passed step 7.
  3. Check the `save_profile` result against the tested settings. If `curve_shaper` contains different values, first save the tested ones with `cs: true` in `save_profile`. If they cannot be saved, stop and tell the user. Ask before turning off any existing startup apply. Once the values match, use `set_startup` with `apply_pbo: true` and verify the returned `saved` values.
  4. Explain that the app applies saved settings at Windows sign-in. From 4.1.1 it can also restore reset CO, CS and PBO after waking from idle sleep while the app is running. BCLK and Scalar are not saved.
