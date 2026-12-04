Success: Replace the raster worker pool hard-kill shutdown with a graceful, bounded shutdown.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Data/Ingest.WriteParallel.cs
Deviation: none
Notes for next session:
- KillWorker is the only raster-worker shutdown. It writes one empty line, closes stdin, waits 3 seconds, then Kill(entireProcessTree: true) and WaitForExit for 2 seconds.
- The process, the reader join, and Done are disposed on every path, including when the process has already exited. No wait is unbounded.
- StopRemaining logs its duration through LogIngestTiming. That line is the stall check. Page assignment and RasterPage progress are unchanged.
