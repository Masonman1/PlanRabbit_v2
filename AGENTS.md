# AGENTS.md

The approved plan is the contract.
Do not invent layout. New sheet UI goes in its own partial.
Do not grow SheetView.xaml.cs, EditorSession.cs, or MainWindow.xaml.cs.
Shared store helpers live in their own files. A concern file does not own helpers used by other concerns.
Leave unstaged edits alone.
Do not copy any file from C:\PlanRabbit or Masonman1/PlanRabbit. Links to old types are forbidden.
Do not read C:\PlanRabbit or Masonman1/PlanRabbit for context.

## Plan Mode and execution

Chat decides whether a packet runs in Plan mode or direct and tells the Architecture Gate bot.  
The packet text itself never contains the words “Plan Mode”, “create a plan”, or “produce a plan”.  

In Plan mode the Architecture Gate bot reviews the plan against the rules in this file and ARCHITECTURE-SCAN.md.  
A clean plan proceeds automatically. A dirty plan receives a correction before any code is written.  

During execution, if a true lock would be violated, stop and write a report.  
The report’s first line is exactly:  
Failed: <one-sentence reason the plan could not be completed>  
The rest of the report contains only: the exact instruction it cannot satisfy, the file or type it needs that is not allowed, and the one-sentence reason that file is required.  
No suggested fix, no alternative design.  

Any report whose first line is exactly “Failed:” is returned to Chat. The Architecture Gate bot does not invent a workaround.

## Cloud agent and Architecture Gate

An approved packet may be launched as a Grok Build cloud agent by the Architecture Gate bot.  
After implementation the Gate bot runs the scans in ARCHITECTURE-SCAN.md.  
Only a clean result authorizes the agent to perform the finish steps below (files.json, STATUS, HANDOFF, test, commit, and push).

## Source of truth

SCHEMA.md names the job sqlite and the app catalog. The job sqlite and the app catalog stay separate.
Database is the source of truth for property values. There is no in-memory bag, cache, or copy that the UI reads from or writes to. Every read comes from the database. Every write goes to the database before the UI shows the new value.
No global surface state. Each method receives the exact target it should read or write.
Any change to bag ownership, cascade rules, or which surface may write which table updates SCHEMA.md in the same plan (or a prior SCHEMA-only plan) before UI work. UI plans do not invent the model.

## Architecture scan

When a scan is requested, read ARCHITECTURE-SCAN.md and run the scans it lists. That file is the only scan source.

## When finished

- Run .\agent-cli.ps1 files (passing the list of paths this plan created or changed). The script remeasures src/, preserves owns and job on remaining paths, preserves concerns and partial on paths the plan does not name, rebuilds the summary, and writes files.json with UTF-8 no BOM and LF. Do not edit files.json by hand or with ConvertFrom-Json.
- Overwrite .ai/STATUS.md with exactly four lines:
  Last completed: <one line>
  Next allowed: <one line>
  Files: <comma-separated list>
  Deviation: none | <one sentence>
- Fully overwrite .ai/HANDOFF.md with this short template (no append, no history):
  Success: <exact Goal line from the plan>
  Files: <comma-separated list>
  Deviation: none | <one sentence>
  Notes for next session:
  - <0-3 short bullets of facts that prevent drift>
- Run dotnet test src/Workbench.Tests/Workbench.Tests.csproj before commit.
- If any fact fails, stop. Write the Failed report. Do not stage, commit, or push.
- Stage every file that was created or modified, including .ai/STATUS.md and .ai/HANDOFF.md.
- Commit with a message matching the Goal/Success line, and push to origin.

## Clean code

- Replace, do not wrap. A fix changes the owning method or file. It does not add a second method that calls the old one, a legacy flag, or a shim between an old shape and a new one. If the old shape is wrong, the owner changes to the right shape and every caller the plan lists is updated in the same plan. There is no parallel path left behind.
- No compatibility layer. No adapter, no fallback that keeps the previous behavior, no dual write, and no feature flag that leaves both implementations live. A change is either the new behavior or it is not in the tree. If a caller cannot be updated inside the plan’s file list, stop under the no-deviation rule.
- Dead code leaves with the fix. When a plan replaces a behavior, it removes the code that only existed for the old behavior. Unused fields, unused methods, and unused branches in the allowed files are deleted in that plan. A comment that says the old path will be removed later is not allowed.
- One owner, one place. The Owns column in files.json stays the contract. A concern does not grow a helper that another concern needs. Shared helpers still live in their own files. New sheet UI still goes in its own partial. SheetView.xaml.cs, EditorSession.cs, and MainWindow.xaml.cs stay wiring only.
- What is not allowed: keeping an old method and adding a new one beside it; adding a boolean that switches between old and new; copying a block and leaving both; adding a migration path.
- A plan does not preserve old rows. Existing test data is discarded. A Done when that converts, migrates, or reads an old shape as the new shape is not allowed. If a plan asks for that, stop and write the report.
- One concern per file. A second concern is a new file in that plan. There is no line-count cap.
- No copied helper. If an owner exists, the plan calls it and lists that file. If none exists, the plan creates it and lists every caller.
- One named apply point. A view effect names the single place that applies it. A second hook is a second path.

## Tests

Workbench.Tests is the only test project. It is a class library. There is no Main and no StartupObject.

Layout:
- Pure/ holds pure helpers. These files have no SQLite and no WPF types.
- Data/Property/ holds property and catalog rules.
- Data/Geometry/ holds geometry store rules.
- Data/Job/ holds job open and last-good rules.
- Support/ holds shared temp catalog, temp job, bag assertion, and layer-setup helpers.

Rules:
- One production concern per test file. A second concern is a new file.
- A pure test does not open a database or reference WPF.
- A data test uses a real temp catalog or job. No mocks for SQLite.
- Shared temp setup and bag comparison live only in Support/. A concern file does not own a helper another concern needs.
- Test the observable contract (written row, copied bag, restored file). Do not test private paths.
- The fact name is the rule it protects.
- Do not add a second test project. Do not restore an Exe or StartupObject.

## Properties plans

A properties plan changes one surface only. The Goal line names the surface (form, Advanced grid, Developer cascade, or a single bag write path).

Every properties plan includes a short "This plan does not:" list that restates the locked rules it must not violate.

The Done when for a properties plan includes a restart smoke: open the surface, change one value, restart the app, confirm the value survived.
