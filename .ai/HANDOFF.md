## Stored shape

- src/Workbench.Data/GeometryStore.ReadSection.cs, StoredFivePointBox: It matches a five-point rectangle with an empty flag list whose last point repeats the first, and ReadSection then removes that point and sets Closed, so the old stored box is returned as the four-corner shape WriteBox writes.
- src/Workbench.Data/GeometryStore.ReadSection.cs, ReadSection: When the first stored point equals the last, it sets Closed, so a repeated endpoint is presented as the closed flag, including a circle the writer stores with the start repeated and Closed left false.
- src/Workbench.Data/GeometryStore.DeleteSection.cs, SamePoints: It matches a section only when every stored point row equals the section point list, so a box ReadSection has already shortened to four corners does not match the five corners still in the table.

## Packet

- Any non-page child selects the node and does not open the page. Overlay and Instance selection returns without OpenClicked. Scale starts from the overlay slot and does not open the page. The instance circle finishes an open draft for that instance, then arms it on the active page. SelectInstanceChild and the overlay-dictionary selection skip are gone.
- Files: src/Workbench.Editor/MainWindow.PageTree.cs, src/Workbench.Editor/MainWindow.PageTree.Select.cs, src/Workbench.Editor/MainWindow.PageTree.Overlay.cs, src/Workbench.Editor/MainWindow.PageTree.Instance.cs, files.csv, .ai/HANDOFF.md, .ai/STATUS.md
- Deviation: none
