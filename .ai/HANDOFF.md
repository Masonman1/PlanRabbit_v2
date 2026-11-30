Success: In SyncSheetJob, write the MainWindow open-folder field into _sheetStandby._folder when the standby view exists. Do not create a standby if it is null. Do not delete _holder or CurrentFolder.
Files: src/Workbench.Editor/MainWindow.Tabs.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- SyncSheetJob writes _openFolder into _sheetStandby._folder before the unchanged-folder return when _sheetStandby already exists.
- A null _sheetStandby stays null. CreateSheetView still sets _folder from _openFolder.
- JobStore._holder and CurrentFolder stay.
