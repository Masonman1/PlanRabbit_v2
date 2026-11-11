## Stored shape

- src/Workbench.Data/GeometryStore.ReadSection.cs, StoredFivePointBox: It matches a five-point rectangle with an empty flag list whose last point repeats the first, and ReadSection then removes that point and sets Closed, so the old stored box is returned as the four-corner shape WriteBox writes.
- src/Workbench.Data/GeometryStore.ReadSection.cs, ReadSection: When the first stored point equals the last, it sets Closed, so a repeated endpoint is presented as the closed flag, including a circle the writer stores with the start repeated and Closed left false.
- src/Workbench.Data/GeometryStore.DeleteSection.cs, SamePoints: It matches a section only when every stored point row equals the section point list, so a box ReadSection has already shortened to four corners does not match the five corners still in the table.

## Packet

- The Scale and start-stop controls stay in the existing indent slot under the expander. The shared-column Grid for children starts after the slot: Icon placeholder, Name, Total, Color picker, Visibility. Controls still line up across child rows. Page rows unchanged.
- Files: src/Workbench.Editor/MainWindow.PageTree.Overlay.cs, src/Workbench.Editor/MainWindow.PageTree.Instance.cs, src/Workbench.Editor/MainWindow.PageTree.OverlaySlot.cs, files.csv, .ai/HANDOFF.md, .ai/STATUS.md
- Deviation: none
