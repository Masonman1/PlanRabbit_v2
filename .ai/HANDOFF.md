Success: Move the Form Builder to call only PropertyStore for reads and layout writes.
Files: .ai/HANDOFF.md, .ai/STATUS.md, SCHEMA.md, files.json, src/Workbench.Editor/Properties/FormBuilderView.xaml.cs, src/Workbench.Editor/Properties/PropertiesDialog.xaml.cs
Deviation: none
Notes for next session:
- Form Builder asks Read for each layout target and key the dialog already classified.
- A template layout write goes through WriteTemplate. A definition layout write goes through WriteDefinition. Those run when the dialog Saves. Cancel does not call them.
- The form grid stays on SaveTool. A definition layout write does not update ToolBag or GeometryBag.
