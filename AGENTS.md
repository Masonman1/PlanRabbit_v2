# AGENTS.md

Read outline.csv, SCHEMA.md, and .ai/STATUS.md before editing.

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

When a packet completes the concern named in its Goal and lists outline.csv in the allowed files, Build sets that row's Status to Done.
If the packet does not allow outline.csv, Build stops and reports under the no-deviation rule.
When a packet touches a file listed in outline.csv, Build updates that row's Lines value.

When finished:
- Overwrite .ai/STATUS.md with exactly four lines:
  Last completed: <one line>
  Next allowed: <one line>
  Files: <comma-separated list>
  Deviation: none | <one sentence>
- Stage every allowed file that was created or modified, including .ai/STATUS.md.
- Commit them together and push.

## Clean code

- Replace, do not wrap. A fix changes the owning method or file. It does not add a second method that calls the old one, a legacy flag, or a shim between an old shape and a new one. If the old shape is wrong, the owner changes to the right shape and every caller in the allowed list is updated in the same packet. There is no parallel path left behind.
- No compatibility layer. No adapter, no fallback that keeps the previous behavior, no dual write, and no feature flag that leaves both implementations live. A change is either the new behavior or it is not in the tree. If a caller cannot be updated inside the allowed list, Build stops under the no-deviation rule.
- Dead code leaves with the fix. When a packet replaces a behavior, it removes the code that only existed for the old behavior. Unused fields, unused methods, and unused branches in the allowed files are deleted in that packet. A comment that says the old path will be removed later is not allowed.
- One owner, one place. The Owns column stays the contract. A concern does not grow a helper that another concern needs. Shared helpers still live in their own files. New sheet UI still goes in its own partial. SheetView.xaml.cs, EditorSession.cs, and MainWindow.xaml.cs stay wiring only.
- Bugs are outline rows. A bug or a change gets a new outline row, or an update to an existing Draft row, before the packet. Status starts as Draft. The packet lists outline.csv. Build sets Done and updates Lines. No silent edits, and no quick fix that skips the row.
- What is not allowed: keeping an old method and adding a new one beside it; adding a boolean that switches between old and new; copying a block and leaving both; adding a migration path unless the schema change itself is the packet and the old column is removed in that same packet.
