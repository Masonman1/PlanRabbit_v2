Success: Update AGENTS.md and CHAT.md so the written contract matches the Architecture Gate workflow. Do not change any other rules.
Files: AGENTS.md, CHAT.md, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- Chat sends the exact packet plus the Plan or direct mode decision to the Architecture Gate bot. A packet never contains the words Plan Mode, create a plan, or produce a plan.
- The Architecture Gate bot authorizes finish steps only after the ARCHITECTURE-SCAN.md scans are clean. A report whose first line is Failed: goes back to Chat.
- SCHEMA.md, database source of truth, files.json regeneration, clean-code rules, tests, properties plans, and the ban on old-repo reads are unchanged.
