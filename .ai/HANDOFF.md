Success: The definitions dialog Save refreshes the Advanced grid once, after the write. Any definition change (Group, DecimalPlaces, Type, or later attributes) is visible before the dialog closes. No per-attribute refresh.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Editor/Properties/AdvancedTree.xaml.cs, src/Workbench.Editor/Properties/EditPropertyDialog.cs, src/Workbench.Editor/Properties/PropertyRowCommands.cs
Deviation: none
Notes for next session:
- Edit Property Save writes the definition, then PaintLock refreshes the Advanced grid once, before the dialog closes.
- Group, DecimalPlaces, Type, and later attributes share that refresh. Attribute editors do not refresh the grid.
- AdvancedTree.Show remains the only group-order apply point. Developer still applies its edit after the dialog returns.
