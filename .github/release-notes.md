## Highlights

- **More reliable CPU tuning.** Missing core numbers, CO values and Curve Shaper values can no longer turn into unintended zeroes.
- **Clearer recovery steps.** The CPU skill checks live settings after sleep. The memory skill explains how to review previous targets and backups.
- **Verified downloads.** The installation guide checks the ZIP against the SHA-256 checksum from the same release.
- **English and Simplified Chinese guides.** Both are included in the download.

Requires Windows 10 / 11 x64 and [AMD Ryzen PBO Studio](https://github.com/lengmo23/RyzenPboStudio/releases/latest) **4.1.0 or later**. See the [installation guide](https://github.com/lengmo23/RyzenPboStudio-MCP/blob/main/docs/installation.md).

## What's Changed

* Reject incomplete tool arguments and oversized pipe requests before forwarding them.
* Stop on invalid or mismatched replies and on failed checks before a write.
* Document task IDs, tray monitoring and sleep behavior in AMD Ryzen PBO Studio 4.1.0 and 4.1.1.
* Update both tuning skills and provide matching installation, usage and troubleshooting guides.
* Improve the simulator and regression tests for task history, CO backoff, profiles and memory settings.
* Check documentation before packaging and run the simulator against both the source build and the packaged EXE in GitHub Actions.

[**Full Changelog**](https://github.com/lengmo23/RyzenPboStudio-MCP/compare/v1.0.0...v1.0.1)
