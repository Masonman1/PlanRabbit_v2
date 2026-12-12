Success: Add last-known-good recovery tests.
Files: src/Workbench.Tests/Data/Job/JobLastGoodTests.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Fault: none
Notes for next session:
- Facts live in Data/Job and use a real temp job.
- The first pulse is immediate, so the wait is a few seconds.
- Each Watch fact calls Stop so the static timer does not leak.
