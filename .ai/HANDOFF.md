## Stored shape

- src/Workbench.Data/GeometryStore.ReadSection.cs, StoredFivePointBox: It matches a five-point rectangle with an empty flag list whose last point repeats the first, and ReadSection then removes that point and sets Closed, so the old stored box is returned as the four-corner shape WriteBox writes.
- src/Workbench.Data/GeometryStore.ReadSection.cs, ReadSection: When the first stored point equals the last, it sets Closed, so a repeated endpoint is presented as the closed flag, including a circle the writer stores with the start repeated and Closed left false.
- src/Workbench.Data/GeometryStore.DeleteSection.cs, SamePoints: It matches a section only when every stored point row equals the section point list, so a box ReadSection has already shortened to four corners does not match the five corners still in the table.

## Packet

- A page node has a visibility toggle. Clicking it writes Visible = false for every overlay on that page and every per-page visibility row for instances that have sections on that page. The page-tree children and the painted sections update. A later click on an instance child or overlay child sets that one child visible again on the page. Last click wins. The summary stays job-wide. The page does not change.
- Files: src/Workbench.Editor/MainWindow.PageTree.cs, src/Workbench.Editor/MainWindow.PageTree.Overlay.cs, src/Workbench.Editor/MainWindow.PageTree.Instance.cs, src/Workbench.Data/GeometryStore.WriteInstance.cs, files.csv, .ai/HANDOFF.md, .ai/STATUS.md
- Deviation: none
