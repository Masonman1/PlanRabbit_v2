## Stored shape

- src/Workbench.Data/GeometryStore.ReadSection.cs, StoredFivePointBox: It matches a five-point rectangle with an empty flag list whose last point repeats the first, and ReadSection then removes that point and sets Closed, so the old stored box is returned as the four-corner shape WriteBox writes.
- src/Workbench.Data/GeometryStore.ReadSection.cs, ReadSection: When the first stored point equals the last, it sets Closed, so a repeated endpoint is presented as the closed flag, including a circle the writer stores with the start repeated and Closed left false.
- src/Workbench.Data/GeometryStore.DeleteSection.cs, SamePoints: It matches a section only when every stored point row equals the section point list, so a box ReadSection has already shortened to four corners does not match the five corners still in the table.

## Packet

- Replace child and summary button faces with 16px icons. Totals right-aligned. Markup stays off.
- Files: src/Workbench.Editor/Icons/Scaled16.png, src/Workbench.Editor/Icons/OnOffGreen16.png, src/Workbench.Editor/Icons/OnOffRed16.png, src/Workbench.Editor/Icons/Overlay16.png, src/Workbench.Editor/Icons/Linear16.png, src/Workbench.Editor/Icons/Lightbulb16.png, src/Workbench.Editor/Icons/Lightbulb16_Off.png, src/Workbench.Editor/Workbench.Editor.csproj, src/Workbench.Editor/MainWindow.PageTree.OverlaySlot.cs, src/Workbench.Editor/MainWindow.PageTree.Instance.cs, src/Workbench.Editor/List/ListRowFormat.cs, files.csv, .ai/HANDOFF.md, .ai/STATUS.md
- Deviation: none
