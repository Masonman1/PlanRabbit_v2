Success: Move the Input tab to call only PropertyStore for reads and existing-instance writes.
Files: .ai/HANDOFF.md, .ai/STATUS.md, SCHEMA.md, files.json, src/Workbench.Editor/Properties/AdvancedTree.xaml.cs, src/Workbench.Editor/Properties/InputView.xaml.cs, src/Workbench.Editor/Properties/PropertiesDialog.xaml.cs, src/Workbench.Editor/Properties/PropertyRowValue.cs
Deviation: none
Notes for next session:
- Input reads each key with PropertyStore.Read on first show and does not reload.
- Existing-instance edits stay in the dialog until accept. Keys the form holds are noted onto that draft. Accept writes those through the form, then Advanced, then Input WriteInstance for keys the form does not hold.
- New-instance insert and template SaveTool still use the existing writers. Cancel writes nothing. Grid Result stays on PropertyGrid.Compute.
