Success: Replace automatic cascade with an explicit Push on PropertyStore.
Files: .ai/HANDOFF.md, .ai/STATUS.md, SCHEMA.md, files.json, src/Workbench.Data/PropertyStore.cs, src/Workbench.Editor/Properties/DeveloperView.xaml, src/Workbench.Editor/Properties/DeveloperView.xaml.cs
Deviation: none
Notes for next session:
- WriteDefinition writes DefaultProperty and PropertyKey only.
- Push property copies the selected key. Push group copies every row in that group. Each call writes one custom ToolBag.
- Copy at create stays. Existing instances stay stale.
