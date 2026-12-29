# Tool reference

**English** | [简体中文](zh-CN/tool-reference.md)

The agent chooses these tools by itself. You do not need to call them by name.

**Read-only** tools never change anything. **Can affect the system** marks tools that write settings or can crash the PC when settings are unstable. All limits are enforced by AMD Ryzen PBO Studio.

- **[Status and results](#status-and-results)** (5 tools)
  - [`get_status`](#get_status)
  - [`get_monitor`](#get_monitor)
  - [`get_tuning`](#get_tuning)
  - [`get_log`](#get_log)
  - [`get_test_result`](#get_test_result)
- **[Tests and measurements](#tests-and-measurements)** (5 tools)
  - [`start_test`](#start_test)
  - [`start_measure`](#start_measure)
  - [`start_align`](#start_align)
  - [`start_htfmax`](#start_htfmax)
  - [`stop_test`](#stop_test)
- **[CPU tuning](#cpu-tuning)** (4 tools)
  - [`apply_co`](#apply_co)
  - [`apply_pbo`](#apply_pbo)
  - [`apply_cs`](#apply_cs)
  - [`limit_ccd`](#limit_ccd)
- **[Memory](#memory)** (3 tools)
  - [`get_memory`](#get_memory)
  - [`list_memory_presets`](#list_memory_presets)
  - [`fill_memory`](#fill_memory)
- **[Profiles and program settings](#profiles-and-program-settings)** (5 tools)
  - [`save_profile`](#save_profile)
  - [`load_profile`](#load_profile)
  - [`set_startup`](#set_startup)
  - [`set_options`](#set_options)
  - [`export`](#export)

## Status and results

### `get_status`

**Read-only**

CPU and cores, the running test or measurement, an interrupted test, a test cut off by a crash that the user handed over to AI (handed_over_test), the last CO write, the startup switches, the program options, and why a test or write is blocked right now (blocked_by). labels maps English names of app controls to the names shown in the app; lang_file is the language file for looking up others, null in English. Call this first, and again after any crash, restart or lost connection.

**Parameters:** None

### `get_monitor`

**Read-only**

Latest CPU readings are under `data`. `htf_limited` indicates HTFmax throttling and `htf_cap_mhz` is the current cap. `bclk_mhz` is the real core clock reference (BCLK2), above 100.2 with a raised base clock. `fmax_mhz` is relative to 100 MHz. When `stale` is true, show the app window and wait for a fresh sample.

**Parameters:** None

### `get_tuning`

**Read-only**

CO per core, PBO limits, Curve Shaper and CCD frequency limits read from the CPU, plus the ranges AI may write. null means unreadable, not 0.

**Parameters:** None

### `get_log`

**Read-only**

Run log lines. Without after: the latest ones. Pass next_after from the previous call as after to get only new lines.

**Parameters:**

- `after` (integer, optional): Return lines after this sequence number
- `limit` (integer, optional): Number of lines, 1 to 500, default 100

### `get_test_result`

**Read-only**

Use the returned `id` to follow a task. For a stress test, read `test.outcome`. A `passed` result with CO changes in `test.events` applies to the final `test.co`. Each entry in `test.stats` summarizes clock speed, temperature, power, current and HTFmax under load. For measurement, alignment or HTFmax, read `measurement.outcome` and `measurement.cores` or `measurement.htfmax`. After sleep, check `get_status` and `get_tuning` before continuing.

**Parameters:**

- `id` (string, optional): ID from `start_test`, `start_measure`, `start_align` or `start_htfmax`. Omit for the latest of up to 10 results since the app started

## Tests and measurements

### `start_test`

**Can affect the system**

Starts a y-cruncher stress test and returns its id at once; follow it with get_test_result. Can crash the PC when CO is unstable.

**Parameters:**

- `mode` (string): Single test BKT, BBP, SFTv4, SNT, SVT, FFTv4, N63 or VT3; YC018 (Pi benchmark); SEQ (tests one after another); COMBO (tests mixed)
- `seconds` (integer, optional): Seconds per round, 1 to 3600. Not for SEQ or YC018
- `rounds` (integer, optional): Rounds, 1 to 1000. Not for SEQ
- `scope` (string, optional): all (default), ccd, each_ccd or custom
- `ccd` (integer, optional): CCD number for scope ccd, from 0
- `cores` (integer[], optional): Physical cores for scope custom
- `auto_adjust` (boolean, optional): true (default): the program raises CO of failing cores and repeats. false: stop at the first error and leave CO alone
- `steps` (object[], optional): 2 to 6 steps for SEQ; omit to use the plan saved in the program
  - `test` (string): Test name, one of the single tests
  - `rounds` (integer, optional): Rounds, 1 to 1000
  - `seconds` (integer, optional): Seconds per round, 1 to 3600
- `tests` (string[], optional): At least 2 tests for COMBO; omit to use the plan saved in the program

### `start_measure`

Measures frequency, effective frequency and voltage of each core under a single-core load and returns an id at once; read the rows with get_test_result. After a voltage alignment the rows also carry align_state and align_delta_mv. Changes no settings.

**Parameters:** None

### `start_align`

**Can affect the system**

Runs Voltage Alignment and returns an id and the longest run time at once; follow it with get_test_result. It sets every core to start_co, then lowers CO by itself, often by far more than 5, until the cores of each CCD need the same voltage and reach their frequency plateau. The PC must stay idle. Can crash the PC; the result is not stability tested. done does not mean aligned: check align_state of every core in the result, high = voltage still above the reference core, low = lowered too far.

**Parameters:**

- `start_co` (integer): CO every core starts from, -30 to 30. 0 is conservative, -10 medium, -20 aims for the lowest voltage

### `start_htfmax`

**Can affect the system**

Heats the CPU with a load that rises over 4 minutes and records how the frequency limit falls with temperature, up to 6 minutes. Returns an `id` for `get_test_result`. `measurement.htfmax` contains `onset_c` (null if no limiting was observed) and the limit at each temperature. Changes no settings, but can crash the PC when CO is unstable. Keep the window visible on 4.1.0. From 4.1.1 sampling continues in the tray.

**Parameters:** None

### `stop_test`

Stops the running test, measurement, HTFmax test or voltage alignment, also one started by the user. Ask before stopping the user's: running.source in get_status tells who started it.

**Parameters:** None

## CPU tuning

For all four tools, `written: false` means the setting was already in effect. If `verified` is false, check `get_tuning` and `get_log` before making another change.

### `apply_co`

**Can affect the system**

Writes CO for the listed cores and leaves the others unchanged. Each core can go at most 5 lower per call. Supply both `core` and `co` for every entry, including zero values. Recheck `get_tuning` after sleep or a restart.

**Parameters:**

- `cores` (object[]): Cores to change
  - `core` (integer): Physical core number as shown in the program, from 0
  - `co` (integer): New CO value; more negative means lower voltage

### `apply_pbo`

**Can affect the system**

Writes only the specified PBO limits, up to `limits.pbo_ceiling` in `get_tuning`. Check `verified`, `failed` and the returned `pbo`. BIOS locks can leave limits unchanged.

**Parameters:**

- `fmax` (integer, optional): FMax in MHz, a multiple of 25; not on Ryzen 5000
- `ppt` (integer, optional): PPT in W
- `edc` (integer, optional): EDC in A
- `tdc` (integer, optional): TDC in A
- `scalar` (integer, optional): PBO Scalar, 1 to 10

### `apply_cs`

**Can affect the system**

Writes Curve Shaper cells on Ryzen 9000 and leaves other cells unchanged. Each cell can go at most 5 lower per call. Supply `band`, `temp` and `value` for every entry, including a value of zero.

**Parameters:**

- `cells` (object[]): Cells to change
  - `band` (string): Frequency band: min, low, med, high or max
  - `temp` (string): Temperature column: low, med or high
  - `value` (integer): New Curve Shaper value

### `limit_ccd`

**Can affect the system**

Limits the maximum frequency of one CCD, or only of some of its cores, until the PC restarts, or for good with set_startup; takes about 15 seconds. With cores, the other cores keep their limit; give a core a higher mhz to release it. mhz 0 undoes the limit AI set, also after the program restarted. Ryzen 7000 / 9000 with CPPC only. A limit set by the user cannot be changed.

**Parameters:**

- `ccd` (integer): CCD number, from 0
- `mhz` (integer): Limit in MHz, 3000 to 7000, or 0 to undo the limit AI set on the whole CCD
- `cores` (integer[], optional): Normally omitted: the limit is meant for the whole CCD. Physical cores of this CCD, only when the user asks to limit single cores; not a fix for cores that fail a test

## Memory

### `get_memory`

**Read-only**

Memory modules (chip maker, density, ranks, PMIC, temperature), EXPO / XMP profiles, and every adjustable setting with its live value, BIOS value and target. The chip revision (A-die or M-die) cannot be read; ask the user. dram_high_voltage = limited means the BIOS reports a 1.43 V DRAM limit.

**Parameters:** None

### `list_memory_presets`

**Read-only**

Memory presets that come with the program or were saved by the user, with data rate, CL and voltages in mV. needs_high_voltage = true means DRAM voltage above 1.43 V.

**Parameters:** None

### `fill_memory`

Fills targets on the **Memory OC** page. Only the user can click **Write to BIOS**. Each fill starts from BIOS settings. Review `changes`, rounded values in `adjusted` and skipped items in `not_filled`. A rejected fill leaves previous targets in place. On a desktop, profile also fills CPU VDDIO with 1.40 V. needs_cpu_vddio = true means a desktop would boot at the default CPU VDDIO of 1.10 V and most likely fail: fill again with Set APU VDDIO in values, 1.40 V by default and 1.50 V at most, before the user writes.

**Parameters:**

- `profile` (integer, optional): EXPO / XMP profile number from get_memory. Give only one of profile, preset and file
- `preset` (string, optional): Preset name from list_memory_presets
- `file` (string, optional): Full path of a memory config file (.json) of this program or of memoryOC
- `values` (object[], optional): Single values, alone or on top of profile, preset or file. DRAM VDD / VDDQ at most 1.43 V
  - `function` (string): Setting name exactly as in get_memory, e.g. "Set Tcl"
  - `value` (string): Value as get_memory shows it, e.g. "30", "1.35" (volts) or "6000" (MT/s)
- `confirm_high_voltage` (boolean, optional): true only after the user accepted DRAM voltage above 1.43 V: from a preset on a board that reports high voltage as limited, or from a file

## Profiles and program settings

### `save_profile`

**Can affect the system**

Saves what the CPU runs now as the program's profile, replacing the saved one, and returns the saved values. The startup apply writes these. Save only values that passed a stability test, after the user agreed.

**Parameters:**

- `co` (boolean, optional): Save CO
- `pbo` (boolean, optional): Save FMax, PPT, EDC and TDC; Scalar is not saved
- `cs` (boolean, optional): Save Curve Shaper

### `load_profile`

Shows the saved values in the program's editors and returns them. Writes nothing to the CPU: use apply_co, apply_pbo and apply_cs for that. null means nothing was saved.

**Parameters:**

- `co` (boolean, optional): Load CO
- `pbo` (boolean, optional): Load FMax, PPT, EDC and TDC
- `cs` (boolean, optional): Load Curve Shaper

### `set_startup`

**Can affect the system**

Sets what the app applies at Windows sign-in. Omitted switches stay unchanged. Compare the returned `saved` values with the tested settings. Ask the user before changing either switch. From 4.1.1, when the app is running and `apply_pbo` is on, it can also restore reset CO, Curve Shaper and PBO values after idle sleep.

**Parameters:**

- `apply_pbo` (boolean, optional): Write the saved CO, Curve Shaper and PBO at startup. Needs a saved CO
- `limit_ccds` (boolean, optional): Write the CCD frequency limits now in effect at startup

### `set_options`

Changes program options and saves them at once; omitted ones stay unchanged. Ask the user first. Expert mode and MCP control can only be switched by the user.

**Parameters:**

- `co_backoff_step` (integer, optional): How far the program raises CO after an error in auto_adjust tests and crash recovery, 1 to 5
- `confirm_exit` (boolean, optional): Ask before the program exits
- `close_to_tray` (boolean, optional): Close the window to the tray. Sampling pauses when hidden, except during tests and measurements from 4.1.1 onward
- `hide_at_startup` (boolean, optional): Stay in the tray when started at Windows sign-in
- `check_updates` (boolean, optional): Check for updates when the program starts

### `export`

Writes a file and returns its path; existing files are kept.

**Parameters:**

- `what` (string): memory: the targets of the MEMORY page as a config file, which then also appears in list_memory_presets. spd: the full SPD report of the memory modules as text
