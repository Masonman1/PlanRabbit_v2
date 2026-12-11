Success: Collapse Advanced and Developer grids into one class.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Editor/Properties/AdvancedTree.xaml, src/Workbench.Editor/Properties/AdvancedTree.xaml.cs, src/Workbench.Editor/Properties/DeveloperView.xaml, src/Workbench.Editor/Properties/DeveloperView.xaml.cs, src/Workbench.Editor/Properties/PropertyList.xaml, src/Workbench.Editor/Properties/PropertyList.xaml.cs
Deviation: none
Notes for next session:
- PropertyList is the only grid edit owner.
- Advanced still drafts and does not call WriteDefinition or WriteTemplate.
- Developer still writes definitions through PropertyStore. Column preference names stay AdvancedGrid and DeveloperGrid.
