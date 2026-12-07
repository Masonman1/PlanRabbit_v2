Success: On the Advanced tab, the definitions dialog Group dropdown is populated from the Advanced group list, in SortOrder. The selected name is written to AdvancedGroup. Free text is not accepted. Structural groups are unchanged.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Editor/Properties/AdvancedTree.xaml.cs, src/Workbench.Editor/Properties/EditPropertyDialog.cs, src/Workbench.Editor/Properties/PropertyRowCommands.cs
Deviation: none
Notes for next session:
- Advanced edit reads ReadAdvancedGroups in SortOrder. The combo is not editable. The selected name is stored on AdvancedGroup before the grid refreshes.
- Developer Group stays KnownGroups. New Property on Advanced still chooses a structural group.
- AdvancedTree.Show remains the only group-order apply point.
