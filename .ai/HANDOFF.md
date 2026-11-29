Success: Give each shared SlotTreeView behavior one apply point. Remove the second apply on the Page tree. Extract shared apply points for the row context menu and for opening the tool editor so every host calls the same method.
Files: src/Workbench.Editor/MainWindow.PageTree.OverlaySlot.cs, src/Workbench.Editor/MainWindow.PageTree.Menu.cs, src/Workbench.Editor/MainWindow.CustomTools.cs, src/Workbench.Editor/MainWindow.Templates.cs, src/Workbench.Editor/Tree/SlotTreeView.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- FitSlot runs only from AlignRow. The page tree does not call it from FillOverlayColumns or FillInstanceColumns.
- SlotTreeView.OpenRowMenu is the only row context menu open. The template tab menu is not a row menu.
- OpenToolEditor is the only default-versus-custom tool editor open. EditDefaultTool still calls SaveToolBag.
