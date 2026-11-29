Success: Make the form database-only. Property values live only in sqlite. Remove the in-memory form bag. Every read comes from the database. Every write goes to the database before the UI shows the new value. Each method receives its target. No static form state.
Files: src/Workbench.Editor/Properties/FormOpener.cs, src/Workbench.Editor/Properties/FormDialog.xaml.cs, src/Workbench.Editor/Properties/AdvancedTree.xaml.cs, src/Workbench.Editor/Properties/InstancePrimitives.cs, src/Workbench.Data/AppCatalog.Property.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- A changed form field is written when that control commits, then the control shows the value read back. OK does not write the other rows.
- Tool Name is written to ToolTemplate, then copied into the dictionary passed to FormOpener.Show so EditDefaultTool and EditCustomTool do not save the previous name.
- AdvancedTree and InstancePrimitives use the open FormDialog. FormOpener has no bag fields.
