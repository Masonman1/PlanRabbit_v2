Last completed: Make the form database-only. Property values live only in sqlite. Remove the in-memory form bag. Every read comes from the database. Every write goes to the database before the UI shows the new value. Each method receives its target. No static form state.
Next allowed: wait for Jim
Files: src/Workbench.Editor/Properties/FormOpener.cs, src/Workbench.Editor/Properties/FormDialog.xaml.cs, src/Workbench.Editor/Properties/AdvancedTree.xaml.cs, src/Workbench.Editor/Properties/InstancePrimitives.cs, src/Workbench.Data/AppCatalog.Property.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
