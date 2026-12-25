# Local transfer reliability check — 25 December 2026

This is a controlled test of the download engine, not a public internet speed benchmark or independent user review.

## Method

The repository's `tests/DynamicRangeBench.cs` was compiled against an isolated copy of the installed Chari Windows executable. It generated a deterministic 32 MiB file locally and served it from a loopback HTTP range server with simulated slower first range. No private download URLs or real user queue data were used.

On the Windows x64 test PC, `DynamicRangeBench.exe --resume` completed with exit code 0. The executable under test had SHA-256:

```
80D32CD55CA18CF1FBF73431F4E9E829112E4B0005B1AAFA4300D98347580E13
```

## Observed output

```
TAIL PASS seconds=7.046 bytes=33554432 ranges=17 splits=1 requests=18 TCPconnections=4
RESUME PASS: paused after committed split, reloaded 18 ranges, byte-identical final file
LEGACY PASS: old uniform range queue kept its 262144 saved bytes and resumed correctly.
```

All three completed 32 MiB files (ordinary transfer, persisted split resume, migrated legacy queue) had matching SHA-256:

```
2A7F9652674B47ECE03B9248C0F0D8FBB399435F11BD03260D4948A8FB0EC1EB
```

## Reproduce

Build the repository on Windows, then run `powershell -NoProfile -ExecutionPolicy Bypass -File scripts\test.ps1`. The script includes the dynamic-range/resume regression. See [CONTRIBUTING](../CONTRIBUTING.md).

## Limits

The test checks the underlying transfer engine's persisted queue reload and byte integrity. It does not establish that a clean end-user installer, browser handoff, a real GUI process-relaunch sequence or external-server throughput is independently verified. Those are distinct tests requested from community contributors. Real speeds depend on the network, server and storage.
