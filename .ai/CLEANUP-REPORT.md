# Cleanup report

## Cross-host behavior

src/Workbench.Editor/MainWindow.PageTree.OverlaySlot.cs FillOverlayColumns and FillInstanceColumns call FitSlot, a second apply of the slot fit on the page tree.
