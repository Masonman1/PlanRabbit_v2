## Stored shape

- src/Workbench.Data/GeometryStore.ReadSection.cs, StoredFivePointBox: It matches a five-point rectangle with an empty flag list whose last point repeats the first, and ReadSection then removes that point and sets Closed, so the old stored box is returned as the four-corner shape WriteBox writes.
- src/Workbench.Data/GeometryStore.ReadSection.cs, ReadSection: When the first stored point equals the last, it sets Closed, so a repeated endpoint is presented as the closed flag, including a circle the writer stores with the start repeated and Closed left false.
- src/Workbench.Data/GeometryStore.DeleteSection.cs, SamePoints: It matches a section only when every stored point row equals the section point list, so a box ReadSection has already shortened to four corners does not match the five corners still in the table.

## Packet

- The bottom-left list is the job-wide summary. Each GeometryInstance appears once. Length is the sum of all sections of that instance. The row has a color picker and a Visible toggle. Color writes the GeometryInstance. Visibility writes the per-page row for every page that has sections of that instance. A later click on a page-tree child overrides that page. Page-tree children still show the per-page total and the per-page visibility. The page does not change.
- Files: src/Workbench.Editor/List/MainWindow.PageList.cs, src/Workbench.Editor/List/ListRowFormat.cs, src/Workbench.Data/GeometryStore.WriteInstance.cs, src/Workbench.Editor/MainWindow.PageTree.Instance.cs, files.csv, .ai/HANDOFF.md, .ai/STATUS.md
- Deviation: none
