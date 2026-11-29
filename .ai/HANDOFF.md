Success: Split MainWindow.Properties.cs so each new file holds one concern. No behavior change.
Files: src/Workbench.Editor/MainWindow.Properties.cs, src/Workbench.Editor/MainWindow.Properties.Ribbon.cs, src/Workbench.Editor/MainWindow.Properties.Layout.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- MainWindow.Properties.cs is gone. The two files are one MainWindow partial. Private members stay visible across them.
- Ribbon show and hide stays on MainWindow.Properties.Ribbon.cs. PropertiesLoaded still calls EnsureFormLayout.
- Form layout memory, including _openForm, stays on MainWindow.Properties.Layout.cs. ReturnFromFormBuilder reads _openForm.
