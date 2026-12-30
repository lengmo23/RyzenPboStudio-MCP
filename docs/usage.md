# Usage guide

**English** | [简体中文](zh-CN/usage.md)

- [Before you start](#before-you-start)
- [CPU overclocking](#cpu-overclocking)
- [Memory overclocking](#memory-overclocking)
- [Continue after a crash or restart](#continue-after-a-crash-or-restart)
- [FAQ](#faq)

## Before you start

1. Save your work and close other demanding programs.
2. Open AMD Ryzen PBO Studio and turn on **Settings → MCP control**. It stays on until you turn it off.
3. Tell your agent what you want:
   - "Show me the current tuning status of my CPU." This only reads data. Start here to check the connection.
   - "Overclock my CPU."
   - "Overclock my memory."
4. Answer the agent's questions. It picks the tools itself, so you do not need to know their names.

Keep the app running and avoid other demanding programs during tests. On 4.1.0 keep the window visible. From 4.1.1, tests and measurements continue collecting data in the tray. Manual sleep or hibernation stops the task.

## CPU overclocking

| Step | What the agent does | What you do |
| --- | --- | --- |
| 1. Check the CPU | Reads the model, clocks, CO and PBO | Choose CPU tuning |
| 2. Set PBO | Recommends and writes PPT / TDC / EDC | Accept the values or keep your own |
| 3. Set goals | Asks for your goals | Choose the clock, the temperature, and conservative, medium or extreme voltage |
| 4. Limit CCD1 (two CCDs only) | Limits the maximum clock of CCD1 | Accept or decline |
| 5. Align voltages | Lowers CO automatically, then checks and corrects it | Wait about 10 minutes, or 20 with two CCDs. Do not use the PC |
| 6. Check clocks and temperature | Runs short tests and adjusts CO or Fmax | If the temperature is above your goal, decide whether to accept it |
| 7. Test stability | Runs the sequential test. The program raises CO on failing cores and repeats | Wait about 80 minutes, longer if errors occur |
| 8. Recheck and save | Measures the temperature again and compares before and after | Decide whether to save the result and apply it at startup |

From 4.1.2, the agent can compare voltages and clocks before and after alignment on each CCD. It can also explain why a core’s CO increased. If a test crashes without identifying a core, the app may raise CO for a group. That alone does not establish which core failed.

## Memory overclocking

1. Learn how to clear the CMOS on your motherboard, and take photos of your important BIOS settings. Unsuitable memory settings can stop the PC from booting.
2. The agent reads your modules, asks for the chip revision, and recommends EXPO or a preset. You choose.
3. The agent fills in the target values on the **Memory OC** page of the program.
4. Check the values, click **Write to BIOS**, then restart. This requires **Expert mode**, which you turn on in Settings.
5. A black screen for a few minutes after the restart is normal. Wait a full 10 minutes before you do anything.
6. Back in Windows, open the program and ask the agent to check that the settings are active.
7. Run TM5 (TestMem5) yourself. The memory passes only when the full run finishes with 0 errors.

## Continue after a crash or restart

1. Open the program again. If **Interrupted test detected** appears, choose **Let AI handle it**. Otherwise, check that MCP control is on.
2. Open your agent in the same folder as before and ask it to continue. It reads its notes from `ryzen-tuning.md` or `ryzen-memory.md`.

## FAQ

**Do I need to reset the BIOS first?**

No. You can start by checking the current settings. The app applies CPU settings immediately. For memory, the agent only fills in targets for you to review.

**Do the settings survive a restart?**

CO, Curve Shaper and PBO take effect immediately and are lost after a restart. Apply them again in the program, or let it apply them at startup. Memory settings are stored in the BIOS. They take effect after a restart and stay active.

**Does the program have to stay open?**

You can close it after applying CPU settings. Keep it running during alignment, measurements and tests.

**What happens after sleep or hibernation?**

From 4.1.1, if sleep interrupted a task, check the active settings before restarting the task. If the app was idle and running with **Apply PBO at startup** enabled, it can restore saved CO, Curve Shaper and PBO values that were reset. See [Troubleshooting](troubleshooting.md#after-sleep-or-hibernation).

**Is the PC guaranteed to be stable after passing the tests?**

No. If it crashes in daily use, raise CO on all cores by 2 to 3. After memory tuning, run TM5 yourself.
