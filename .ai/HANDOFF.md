# HANDOFF
Last completed: SCHEMA.md adds stored Result to GeometryBag only
Files: SCHEMA.md, .ai/HANDOFF.md, .ai/STATE.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- Result is a stored column on GeometryBag only. DefaultProperty and ToolBag still say Result is computed and is not stored.
- A new instance copy includes Result. Kinds and templates do not store Result.
- No code change. A GeometryBag missing Result is dropped. Old rows are not copied.
