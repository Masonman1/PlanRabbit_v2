# HANDOFF
Last completed: CellEdit accepts any IComputedRow so both surfaces can share the session.
Files: src/Workbench.Editor/Properties/CellEdit.cs, src/Workbench.Editor/Properties/AdvancedTree.xaml.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- CellEdit.Begin and CellEdit.Row take IComputedRow. AdvancedRow and DeveloperRow both implement it.
- Advanced CellEnd casts the session row back to AdvancedRow. The bag write and the single Compute on Enter are unchanged.
- DeveloperView still keeps its own edit fields. Paste does not write. Result is not stored on tools.
