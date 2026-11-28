# HANDOFF
Last completed: Form and Advanced load against an already-written instance and evaluate on load
Files: src/Workbench.Editor/Properties/FormOpener.cs, src/Workbench.Editor/Properties/AdvancedTree.xaml.cs, src/Workbench.Editor/MainWindow.CustomTools.cs, files.json, .ai/HANDOFF.md, .ai/STATE.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- CreateToolInstance writes the instance, then FormOpener.Show. A passed instance loads as ExistingInstance, so the form and the Advanced grid both read that bag.
- AdvancedTree.Load runs Compute and sets Result before ItemsSource. A Formula cell edit still evaluates and writes Result. The three system primitives are evaluated and are not stored.
- Cancel deletes the instance that was written for the form.
