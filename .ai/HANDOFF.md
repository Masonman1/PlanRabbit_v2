Success: Ingest must keep live workers equal to the parallel cap (currently 12) while pages remain queued. Find and remove the reason the pool stops at ~5 workers. Parallel cap stays 12. UseTiling stays false.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Data/Ingest.WriteParallel.cs
Deviation: none
Notes for next session:
 - An idle child is reused only when live count is already at the cap. Below the cap the next page starts a new child.
 - ParallelCap still returns 12. UseTiling is still false.
 - Smoke of the Novel University Hill PDF peaked at live=12 (freshStarts=12, reuses=13) with wall 58559 ms.
