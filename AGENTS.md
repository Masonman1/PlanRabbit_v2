# AGENTS.md

Prefer agent-cli.ps1 for status, handoff, and schema. Read the full files only when the CLI is not enough.

Do not invent layout. Touch only files the packet lists.
New sheet UI goes in its own partial. Do not grow SheetView.xaml.cs, EditorSession.cs, or MainWindow.xaml.cs.
Shared store helpers live in their own files. A concern file does not own helpers used by other concerns.
Leave unstaged edits alone.
Do not copy any file from C:\PlanRabbit or Masonman1/PlanRabbit. Links to old types are forbidden.
Do not read C:\PlanRabbit or Masonman1/PlanRabbit for context.

Build does not deviate.
If Build cannot complete the packet exactly as written without touching a file outside the allowed list or inventing layout, it stops and writes a report.
The report contains only: the exact instruction it cannot satisfy, the file or type it needs that is not allowed, and the one-sentence reason that file is required.
No suggested fix, no alternative design.

## Packet file list

Before writing a packet, search the current committed tree for every symbol the change will touch (method names, class names, preference keys, XAML element names, and any other identifier the change must alter).

Every file that contains one of those symbols is listed in the Allowed files section.

If the search returns incomplete or empty results, do not write the packet. Say what could not be found and stop.

Do not write a packet from STATUS.md, HANDOFF.md, or earlier reads alone.

A packet no longer needs an outline row. The Goal line is the concern.
Every packet refreshes files.json by running .\agent-cli.ps1 files, passing the paths the packet creates or changes. The script remeasures src/, skips bin/ and obj/, and sets concerns and partial on every file the packet creates or changes. files.json is one object with a summary key and a files key. The summary holds generated (ISO timestamp), totalFiles, totalLines, concernsOver1 (array of paths where concerns > 1), largeFiles (top 5 paths by lines with the count in parentheses), and partialGroups (object of Partial string to count). The files array holds one object per file under src/ outside bin/ and obj/. Each object has path, lines, size, owns, job, concerns, partial. Each file is listed once. lines is the line count. size is the file size in bytes. A deleted file is absent. The array is sorted by path. owns and job stay on a path that remains. concerns and partial stay on a path the packet does not change. A new file's owns field is filled in the packet that creates it. job may stay empty. concerns is the number of concerns in that file. partial names each of MainWindow, SlotTreeView, SheetView, AppCatalog, GeometryStore, JobStore, PageStore, and Ingest that the file is part of, in that order, separated by a semicolon, and is empty when the file is part of none of them. A future packet cannot put build output back in the inventory.

When finished:
- Run .\agent-cli.ps1 files (passing the list of paths this packet created or changed). The script remeasures src/, preserves owns and job on remaining paths, preserves concerns and partial on paths the packet does not name, rebuilds the summary, and writes files.json with UTF-8 no BOM and LF. Do not edit files.json by hand or with ConvertFrom-Json.
- Overwrite .ai/STATUS.md with exactly four lines:
  Last completed: <one line>
  Next allowed: <one line>
  Files: <comma-separated list>
  Deviation: none | <one sentence>
- Fully overwrite .ai/HANDOFF.md with this short template (no append, no history):
  # HANDOFF
  Last completed: <exact Goal line>
  Files: <comma-separated list>
  Deviation: none | <one sentence>
  Notes for next session:
  - <0-3 short bullets of facts that prevent drift>
- Stage every allowed file that was created or modified, including .ai/STATUS.md and .ai/HANDOFF.md.
- Commit them together and push.

## Clean code

- Replace, do not wrap. A fix changes the owning method or file. It does not add a second method that calls the old one, a legacy flag, or a shim between an old shape and a new one. If the old shape is wrong, the owner changes to the right shape and every caller in the allowed list is updated in the same packet. There is no parallel path left behind.
- No compatibility layer. No adapter, no fallback that keeps the previous behavior, no dual write, and no feature flag that leaves both implementations live. A change is either the new behavior or it is not in the tree. If a caller cannot be updated inside the allowed list, Build stops under the no-deviation rule.
- Dead code leaves with the fix. When a packet replaces a behavior, it removes the code that only existed for the old behavior. Unused fields, unused methods, and unused branches in the allowed files are deleted in that packet. A comment that says the old path will be removed later is not allowed.
- One owner, one place. The Owns column stays the contract. A concern does not grow a helper that another concern needs. Shared helpers still live in their own files. New sheet UI still goes in its own partial. SheetView.xaml.cs, EditorSession.cs, and MainWindow.xaml.cs stay wiring only.
- Bugs are not outline rows.
- What is not allowed: keeping an old method and adding a new one beside it; adding a boolean that switches between old and new; copying a block and leaving both; adding a migration path.
- A packet does not preserve old rows. Existing test data is discarded. A Done when that converts, migrates, or reads an old shape as the new shape is not allowed. If a packet asks for that, Build stops and writes the report.
- One concern per file. A second concern is a new file in that packet. There is no line-count cap.
- No copied helper. If an owner exists, the packet calls it and lists that file. If none exists, the packet creates it and lists every caller.
- One named apply point. A view effect names the single place that applies it. A second hook is a second path.

## Properties packets

Before writing a packet that touches the properties layer (DefaultProperty, ToolBag, GeometryBag, form, Advanced grid, Developer tab, or Formula write path), wait for the PlanRabbit_v2 packet scan bot. List every file that contains a symbol the change will touch. If the search is incomplete, do not write the packet.

A properties packet changes one surface only. The Goal line names the surface (form, Advanced grid, Developer cascade, or a single bag write path).

Every properties packet includes a short "This packet does not:" list that restates the locked rules it must not violate.

Any change to bag ownership, cascade rules, or which surface may write which table is a SCHEMA.md update packet first. UI packets do not change the model.

The Done when for a properties packet includes a restart smoke: open the surface, change one value, restart the app, confirm the value survived.
