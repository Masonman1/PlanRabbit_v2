## Stored shape

- src/Workbench.Data/GeometryStore.ReadSection.cs, StoredFivePointBox: It matches a five-point rectangle with an empty flag list whose last point repeats the first, and ReadSection then removes that point and sets Closed, so the old stored box is returned as the four-corner shape WriteBox writes.
- src/Workbench.Data/GeometryStore.ReadSection.cs, ReadSection: When the first stored point equals the last, it sets Closed, so a repeated endpoint is presented as the closed flag, including a circle the writer stores with the start repeated and Closed left false.
- src/Workbench.Data/GeometryStore.DeleteSection.cs, SamePoints: It matches a section only when every stored point row equals the section point list, so a box ReadSection has already shortened to four corners does not match the five corners still in the table.

## Packet

- The page visibility button toggles all children on that page. If any child is visible, click turns them all off. If all are off, click turns them all on. A later click on a child can override that one. The page does not change.
- Files: src/Workbench.Editor/MainWindow.PageTree.cs, src/Workbench.Editor/MainWindow.PageTree.Instance.cs, src/Workbench.Editor/MainWindow.PageTree.Overlay.cs, src/Workbench.Data/GeometryStore.WriteInstance.cs, files.csv, .ai/HANDOFF.md, .ai/STATUS.md
- Deviation: none
