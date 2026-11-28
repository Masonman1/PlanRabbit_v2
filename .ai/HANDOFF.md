# HANDOFF
Last completed: Any cell edit triggers Compute (shared in PropertyGrid)
Files: src/Workbench.Editor/Properties/PropertyGrid.cs, src/Workbench.Editor/Properties/AdvancedTree.xaml.cs, src/Workbench.Editor/Properties/DeveloperView.xaml.cs, files.json, .ai/HANDOFF.md, .ai/STATE.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- PropertyGrid.Compute is the only place that sets Result. Advanced and Developer call it on load and after a stored-column edit.
- Instance edits write that Result map through WriteFormulaResults. A non-formula instance edit writes the formula text just read back. Tool and Developer edits do not write Result.
- FormulaMath stays in DeveloperView.xaml.cs.
