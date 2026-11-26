# HANDOFF
Last completed: SCHEMA.md adds the stored columns so DefaultProperty, ToolBag, and GeometryBag match for clean copy (Result remains computed)
Files: SCHEMA.md, .ai/HANDOFF.md, .ai/STATE.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- Common stored columns are Name/Label (Label), Formula, Input Units (InputUnits), Output Units (Units), Lock (Locked), Lightbulb (Input), and AdvancedGroup. Group is only on DefaultProperty.
- Result is computed and is not stored.
- A Developer cascade and a new ToolBag or GeometryBag instance copy that full stored set from the source. Code and write paths were not changed. A GeometryBag missing those columns is dropped.
