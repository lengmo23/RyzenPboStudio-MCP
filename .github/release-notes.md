## Highlights

- **More detailed results.** With AMD Ryzen PBO Studio 4.1.2, agents can tell errors reported for individual cores from group CO increases and compare clocks and voltages before and after alignment on each CCD.
- **PBO changes checked per limit.** The CPU skill compares every requested PBO value with live readings and reports limits that differ or cannot be read.
- **Temperature goals reported separately.** A passed stability test no longer hides a missed temperature target.
- **Argument checks.** The server rejects misspelled arguments before any part of a request reaches AMD Ryzen PBO Studio.

Requires Windows 10 / 11 x64 and [AMD Ryzen PBO Studio](https://github.com/lengmo23/RyzenPboStudio/releases/latest) **4.1.0 or later**. The new result details require 4.1.2 or later. See the [installation guide](https://github.com/lengmo23/RyzenPboStudio-MCP/blob/main/docs/installation.md).

## What's Changed

* Reject unknown tool arguments, including misspelled fields inside lists.
* Document `test.core_stats` and `measurement.alignment_chart` in `get_test_result`. The CPU skill uses the original result fields when these details are unavailable.
* Explain estimated EDC readings and the raw values kept alongside them in live monitoring and stress test statistics.
* Explain the per-limit results of `apply_pbo` and the read status of each PBO limit, including how to interpret replies from older versions.
* Check support for each control from live readings instead of the processor generation.
* Compare saved settings with the tested values before enabling startup apply, and stop if a required value is missing or differs.
* Follow long logs page by page using the returned cursor.
* Extend the simulator and regression tests to cover the new result details, PBO verification and argument checks.

[**Full Changelog**](https://github.com/lengmo23/RyzenPboStudio-MCP/compare/v1.0.1...v1.0.2)
