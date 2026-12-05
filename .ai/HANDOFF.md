Success: One opener for the Properties dialog. Callers pass explicit ids only.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, SCHEMA.md, src/Workbench.Data/AppCatalog.ItemKind.cs, src/Workbench.Data/GeometryStore.LoadJob.cs, src/Workbench.Editor/MainWindow.CustomTools.cs, src/Workbench.Editor/MainWindow.PageTree.Instance.Properties.cs, src/Workbench.Editor/MainWindow.PageTree.Instance.Sync.cs, src/Workbench.Editor/MainWindow.PageTree.cs, src/Workbench.Editor/MainWindow.Summary.cs, src/Workbench.Editor/MainWindow.Templates.Form.cs, src/Workbench.Editor/Properties/FormOpener.cs, src/Workbench.Editor/Properties/PropertiesDialog.xaml.cs
Deviation: none
Notes for next session:
- PropertiesDialog.Show is the only opener. Targets are NewInstance(itemId, jobFolder), ExistingInstance(instanceId, jobFolder), DefaultItem(itemId), and CustomItem(itemId).
- A page-tree instance row carries InstanceId. Callers pass that id and Session.Folder. The opener does not read _instanceNodes or _openFolder.
- Name stays the bag Name formula. A new instance stores ToolId as the item id and does not fill Name from ToolTemplate.Name. Form Builder and cascade are unchanged.
