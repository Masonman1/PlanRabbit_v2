Success: Move the Developer tab to call only PropertyStore for reads and Definition writes.
Files: .ai/HANDOFF.md, .ai/STATUS.md, SCHEMA.md, files.json, src/Workbench.Data/PropertyStore.cs, src/Workbench.Editor/Properties/DeveloperView.xaml.cs
Deviation: none
Notes for next session:
- Developer asks DefinitionKeys, then Read for each definition target and key.
- A definition write goes through WriteDefinition. Delete, and the old row after a rename or group move, goes through DeleteDefinition. Those writes do not update ToolBag or GeometryBag.
- WriteDefaultProperty stays for the other callers. An explicit push into existing ToolBags is a later packet.
