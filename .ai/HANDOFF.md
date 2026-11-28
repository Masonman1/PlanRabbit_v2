# HANDOFF
Last completed: Advanced grid uses one CellEdit session and AdvancedRow notifies. CellEnd writes the bag then calls Compute once. WriteInstanceResults no longer calls Compute.
Files: src/Workbench.Editor/Properties/AdvancedTree.xaml.cs, src/Workbench.Editor/Properties/PropertyGrid.cs, src/Workbench.Editor/Properties/CellEdit.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- PropertyGrid.Session is the one CellEdit. Advanced begin, validate, and end use it.
- AdvancedRow raises PropertyChanged. An instance formula edit calls Compute once, then WriteInstanceResults stores that map. WriteInstanceResults does not call Compute.
- A tool or default edit writes the bag, then Compute runs once. Result is not stored on tools.
