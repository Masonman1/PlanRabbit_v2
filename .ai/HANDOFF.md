Success: Delete _holder and CurrentFolder. Move Open and Release onto a handle that lives as a MainWindow instance field. Update every caller. Close the failed-reopen gap by calling ClearPagePane or LoadPagePane from the Editor release paths so SyncSheetJob runs. Keep the MainWindow open-folder field and the SheetView folder field.
Files: src/Workbench.Data/JobStore.Open.Core.cs, src/Workbench.Data/JobStore.SaveProperties.cs, src/Workbench.Data/JobStore.SoftDelete.cs, src/Workbench.Data/JobStore.Restore.cs, src/Workbench.Data/JobStore.Move.cs, src/Workbench.Editor/Job/OpenJob.xaml.cs, src/Workbench.Editor/Job/JobProperties.xaml.cs, src/Workbench.Editor/Job/MoveJob.xaml.cs, src/Workbench.Editor/MainWindow.xaml.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- JobStore.Open and Release take JobStore.OpenJobHolder. MainWindow._jobHandle holds it. _openFolder and SheetView._folder stay.
- SaveProperties, SoftDelete, Restore, and MoveTo pass that handle into Release. A failed move reopens the connection on the same handle.
- Delete, restore, move, and properties release callbacks clear _openFolder and call ClearPagePane. Properties failure then calls LoadPagePane. Delete, restore, and move failure reopen through OpenFolder, which calls LoadPagePane.
