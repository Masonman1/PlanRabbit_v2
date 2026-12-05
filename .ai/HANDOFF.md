Success: Home ribbon default tool goes straight to the Properties dialog. Remove the tool-choice popup.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Editor/MainWindow.Properties.Ribbon.cs, src/Workbench.Editor/Tool/LinearToolList.cs, src/Workbench.Editor/Tool/MainWindow.ToolPick.cs
Deviation: none
Notes for next session:
- Home Linear reads the stored default with LinearToolList.StoredDefault and opens it through ShowToolForm as FormOpen.DefaultTool. The click does not arm the sheet and does not create an instance.
- LinearToolPick and ToolPick are gone. StartCustomTool still creates an instance through CreateToolInstance.
- StoredDefault returns the catalog row whose id is linear and whose IsDefault is not 0. Load still supplies an in-memory default when Order finds none. Templates still call Load.
