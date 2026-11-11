## Stored shape

- src/Workbench.Data/GeometryStore.ReadSection.cs, StoredFivePointBox: It matches a five-point rectangle with an empty flag list whose last point repeats the first, and ReadSection then removes that point and sets Closed, so the old stored box is returned as the four-corner shape WriteBox writes.
- src/Workbench.Data/GeometryStore.ReadSection.cs, ReadSection: When the first stored point equals the last, it sets Closed, so a repeated endpoint is presented as the closed flag, including a circle the writer stores with the start repeated and Closed left false.
- src/Workbench.Data/GeometryStore.DeleteSection.cs, SamePoints: It matches a section only when every stored point row equals the section point list, so a box ReadSection has already shortened to four corners does not match the five corners still in the table.

## Packet

- The page background is pure white. After quantization, the background palette entry is forced to (255, 255, 255) and near-white pixels are remapped to it. The .raw speed path is unchanged. Existing jobs need a re-ingest.
- Files: src/Workbench.Data/Ingest.TiffEncode.cs, files.csv, .ai/HANDOFF.md, .ai/STATUS.md
- Deviation: none
