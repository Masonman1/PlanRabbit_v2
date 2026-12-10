Success: Move the Advanced tab to call only PropertyStore for reads and existing-instance writes.
Files: .ai/HANDOFF.md, .ai/STATUS.md, SCHEMA.md, files.json, src/Workbench.Editor/Properties/AdvancedTree.xaml.cs, src/Workbench.Editor/Properties/FormView.xaml.cs, src/Workbench.Editor/Properties/PropertiesDialog.xaml.cs
Deviation: none
Notes for next session:
- Advanced reads each key with PropertyStore.Read on first show and does not reload.
- Existing-instance edits stay in the dialog until accept. Keys the form holds are noted onto that draft. Accept writes those through the form, then WriteInstance for keys the form does not hold.
- New-instance insert and template SaveTool still use the shared rows. Cancel writes nothing. Grid Result stays on PropertyGrid.Compute.
