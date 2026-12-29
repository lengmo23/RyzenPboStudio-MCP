---
name: ryzen-memory-tuning
description: Inspect or tune DDR5 memory on AMD Ryzen with AMD Ryzen PBO Studio via ryzen-pbo-studio MCP. Use for EXPO / XMP, memory timings, presets, verifying settings after a restart, or recovering from boot failures and memory errors after tuning. The user writes to the BIOS. Chinese examples include 查看内存参数, 超内存, 内存超频, 开 EXPO, 调时序, 选内存预设, 超内存后开不了机, 内存报错.
---

# Ryzen memory overclocking for beginners

You read, choose and fill in the settings. **The user clicks the button in the app that writes them to the BIOS.** Ask only one or two questions at a time and explain in plain words.

Wrong memory settings can keep the PC from booting until the CMOS is cleared, and unstable ones can damage files. This is mainly for DDR5 desktops. DDR4 (Ryzen 5000) is not supported.

Do only the memory part the user asked for. Do not require the CPU to be overclocked before or after it. If the user wants to overclock the CPU, use ryzen-pbo-tuning, but do not change both at the same time, or errors cannot be traced to their cause.

If the user asks whether to reset the BIOS first, answer no. Memory settings are written to the BIOS, take effect after a restart and stay in effect. They do not need to be applied each time the app opens, unlike CO and PBO for the CPU.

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

## Step 1: Read the current state

Call `get_status` first. On `not_connected` or `not_allowed`, ask the user to open the app and turn on **Settings → MCP control**. Once connected, read `get_memory` and summarize the following.

- The number of modules, the capacity of each, single- or dual-rank (`ranks` of 1 is single, 2 is dual) and the chip maker
- The EXPO / XMP profiles in `profiles` and how their frequency, timings and voltages compare with `settings[].live`. A match alone cannot tell you how the settings were applied.
- The DRAM voltage range reported by the BIOS (`dram_high_voltage`). A `null` value means unknown. Check the actual voltages separately in `modules[].pmic` when available.

If `ready` is `false`, wait a moment and read again. If it stays `false`, this board does not support writing memory settings from the app, and the user can only set them by hand in the BIOS.

For a status check, stop after summarizing the readings. Do not create files, fill targets or run tests. For tuning, read any existing `ryzen-memory.md` in the current directory before updating it. Preserve the original settings, profiles and the user's choices. **Record the actual targets before asking the user to write** so they can be checked after a restart or failed boot.

## Step 2: Identify the chips

The app cannot read the chip revision, so ask the user. For SK hynix chips, ask whether they are **A-die or M-die**:

- 24 Gbit chips (`chip_gbit` is 24, common on 24 GB and 48 GB modules) are usually M-die.
- 16 Gbit chips can be either. Ask the user to check the product page or the label on the module, or search by the model in `part_number`.
- If it cannot be confirmed, treat it as unknown and use EXPO only. Do not guess.

## Step 3: Choose a plan

First list the presets with `list_memory_presets`. Use the exact returned `name` for `preset` and `ddr_rate` for the frequency. On laptops follow "Laptops" before considering any desktop plan. If a required profile or preset is missing, report it and do not invent a replacement.

| Situation | Plan |
| --- | --- |
| SK hynix A-die, single-rank | `HynixA-extreme`, starting from 6000 CL28 |
| SK hynix A-die, dual-rank, or the user is worried about not booting | `HynixA-soft`, starting from 6000 CL28 |
| SK hynix M-die, 16 Gbit chips | `HynixM`, starting from 6000 CL28 |
| SK hynix M-die, 24 Gbit chips | Try 6000 CL28 from `HynixA-soft`. These settings were made for A-die, so tell the user it is only an attempt |
| Samsung, Micron and other chips | See "Chips without a preset" |
| 4 modules installed, or unknown chips | EXPO only: `fill_memory` with `profile` |
| Laptop | See "Laptops" |

- Explain the preset's frequency, CL and voltages, and where it is more aggressive than EXPO. The user chooses.
- soft only has looser timings. **Its voltages are the same as extreme**, so it is no way around a voltage limit.
- Once 6000 is stable and the user wants more, try 6200 and then 6400, one step at a time. 8000 demands a lot from the board and CPU and is not recommended for beginners.
- If EXPO has never been verified, turn on EXPO first and ask the user to run TM5 once. If EXPO is not stable, do not go further.

## Step 4: Check the PMIC high-voltage mode

The PMIC on the module supplies the memory voltage. Without **high-voltage mode** it reaches only about 1.43 V. With it, the app can set up to 1.65 V. If the voltage does not follow, the PC shows errors or does not boot.

- The preset's `needs_high_voltage` is `false`: high-voltage mode is not needed, go on. 6000 CL28 is 1.43 V in every series.
- It is `true` and `dram_high_voltage` is `unlocked`: the BIOS reports a higher range. State the target voltage, remind the user about memory cooling and obtain their agreement. Verify the actual voltage after restart.
- It is `true` and `dram_high_voltage` is `limited`: the BIOS reports a limit. Offer three options:
  1. Use 6000 CL28 at 1.43 V or EXPO instead (recommended).
  2. Ask the user to turn on the memory high-voltage mode in the BIOS (the name differs by brand, often High Voltage Mode), restart, and read again.
  3. Pass `confirm_high_voltage: true` only after the user has clearly accepted the risk.

## Step 5: Fill in and write

1. Ask the user to save their work, back up important files, take phone photos of the important BIOS settings, and **confirm that they know how to clear the CMOS** (jumper or button on the board, or removing the battery). If they do not, teach them before going on.
2. Check `get_status` for `blocked_by` or `interrupted_test` before filling. Wait for the user to resolve any interruption. Call `fill_memory` with the complete plan each time. For a configuration file, inspect the supplied JSON as data and state its frequency and voltages before filling. If you cannot read them, ask the user for the missing details. Pass the full path in `file`. High voltage from a file requires explicit agreement even when the BIOS reports `unlocked`.
3. Check the result before asking the user to write. A rejected fill can leave old targets on screen.
   - `voltage_unconfirmed`: explain the reported voltage and risk. Retry with `confirm_high_voltage: true` only after the user explicitly accepts that voltage.
   - `connection_lost`, `timeout` or `invalid_reply`: check `get_status` and compare `get_memory` targets with the plan before deciding whether to retry.
   - Review `changes` and any `adjusted` values rounded to BIOS steps with the user. If there are no changes, check `bios` and `live` before suggesting a write.
   - `not_filled`: tell the user what was not filled in. Do not write if it involves the frequency, primary timings or voltages.
   - `needs_cpu_vddio` is `true` (desktop only): the targets do not include CPU VDDIO, for example with a configuration file or single values. The board would use its 1.10 V default, and the PC will most likely not boot. After agreeing with the user, call `fill_memory` again with the same parameters plus `Set APU VDDIO` in `values`: **1.40 V by default, 1.50 V at most**. The app refuses more. **Do not ask the user to write until it is `false`.** The app only warns about this and does not stop the user. With `profile`, the app fills in 1.40 V itself: tell the user, because EXPO does not define this voltage.
   - `out_of_range`: the board does not support these settings. Use the next lower preset. Do not alter values yourself to make them fit.
4. Ask the user to open the **Memory OC** page, check the target values, click **Write to BIOS** and restart. If `expert_mode` is `false`, **Expert mode** must first be turned on in **Settings**.

Remind the user that the memory is trained again after the restart: **a black screen for several minutes is normal. Wait the full 10 minutes before doing anything.**

## Step 6: Verify after the restart

1. Read `ryzen-memory.md`, then `get_status` and `get_memory`. Compare `settings[].live` with the recorded targets. Use `bios` to distinguish saved settings from the ones actually running.
2. With a preset or file above 1.43 V, look at `vdd_v` and `vddq_v` in `modules[].pmic`. If the readings are unavailable, report the voltage as unverified. If they still measure about 1.43 V, high-voltage mode is not working: switch back to a 1.43 V plan at once.
3. Read CO with `get_tuning` and record it. With negative values, TM5 errors may also come from CO: ask the user to set CO back to 0 and test again first. Only if errors remain is it a memory problem.
4. **Ask the user to run TM5 (TestMem5) themselves.** It passes only if the whole run finishes with 0 errors. You cannot run it for them, and y-cruncher in the app is no substitute.
   During the test you may read `get_memory` once a minute. Suggest better cooling if the memory goes above 55 °C.

| TM5 result | Action |
| --- | --- |
| 0 errors | Done, or ask whether to go one step up |
| Errors or a crash | Change extreme to soft; if that fails, go one frequency step down, and finally back to EXPO |
| Errors only when hot | Improve cooling first, then test again |

Change only one step at a time, and do not work on important files until the test has passed.

## The PC does not boot

1. First wait the full 10 minutes. Some boards restart a few times by themselves and then return to default settings.
2. Still a black screen: shut down, disconnect the power and clear the CMOS. A laptop may have to be opened to disconnect the battery.
3. Once Windows starts, the BIOS is back at its defaults, so PBO, fans, boot order and so on must be set again.
4. Read `ryzen-memory.md`, find the settings that failed, mark them as unusable and pick a more conservative plan.
5. After two failed boots in a row, stop and stay with EXPO.

If the PC boots and the user wants to revert, match `ryzen-memory.md` to a known stable `memory_backup_*.json` in `profiles`. The newest backup only records what preceded the last write. If the stable backup is unclear, ask when the settings were last stable before choosing a file. Have the user use **Import** on **Memory OC** and review skipped or adjusted settings. `Auto` entries keep the current BIOS values, so restoring an earlier Auto setting may require the user to select it in the BIOS. Have the user verify the targets before writing and check the live values again after restart.

## Chips without a preset

There are no desktop presets for Samsung, Micron, Nanya, CXMT and other chips. Research them and make a recommendation:

1. Search by chip maker, chip capacity, ranks and `part_number`, and find at least two measured results that agree with each other.
2. If there is no reliable source, say so and use EXPO only.
3. Start from EXPO and make small changes with `profile` plus `values` in `fill_memory`. Change only the frequency or only the primary timings each time.
4. DRAM voltage 1.43 V at most, SOC no more than 1.25 V. Do not change termination resistance or drive strength.
5. Before filling in, show the user the settings and their sources, and **state clearly that AI recommends them based on research and that they have not been verified**. Fill them in only after the user agrees.

## Laptops

- If `laptop` is `true`, use a preset from `猫娘内存OC-笔记本内存参数` with the matching chip maker, starting with the lowest frequency and the loosest CL. **Never use a desktop preset**: their CPU VDDIO is 1.40 V or more.
- First explain that **these settings are not guaranteed to work, and if the PC does not boot, it may have to be opened to disconnect the battery**. Go on only if the user confirms they can handle that. Otherwise stop.
- Do not overclock soldered memory, or when no module information can be read (`modules` is empty).

**Too much CPU VDDIO burns out the CPU**, and the presets leave it on Auto. Do not fill it in and do not raise it for stability. The app refuses more than 1.20 V, and do not suggest that the user raise it by hand. The desktop rule for `needs_cpu_vddio` does not apply here.

## Always ask the user first

- Whether the chips are A-die or M-die, and which plan to use
- Before using settings recommended by AI itself, or voltages above 1.43 V
- Every time before asking the user to write to the BIOS

## When finished

Compare the frequency, primary timings and voltages before and after in a short table, and list the tests that were run. If TM5 has not been run, clearly write "stability not verified" and remind the user again to run TM5. Remind the user to save a copy with the BIOS profile function, because the settings must be made again after a BIOS update or a CMOS clear. If the user wants to keep a memory configuration, export it with `memory` in `export` to the app's `dram` folder, where it can be used as a preset next time. If the user also wants to overclock the CPU, use ryzen-pbo-tuning.
