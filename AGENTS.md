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
