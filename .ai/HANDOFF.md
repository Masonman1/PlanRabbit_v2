- Nothing calls the duplicate command. MainWindow.Duplicate and SheetView.DuplicateSource live in MainWindow.Duplicate.cs, and no other file names them. review.
- Nothing calls SummaryList. MainWindow.SummaryList declares the filter, and ReloadInstanceLists fills the page list from PageList. review.
- Nothing calls SummaryListLength. MainWindow.SummaryListLength declares the sum, and ReloadInstanceLists asks PageListLength for the row length. review.
- Nothing calls PageListSelect. MainWindow.PageListSelect declares the method and MainWindow.Selection, and the page-list rows go through ListOpenSheet and AttachListArm. review.
- Nothing reads Legend.Burns. Legend declares the const, and no file reads it. review.

## Packet

- Scan the draw layer for dead code. A method, a field, or a file nothing calls.
- Files: .ai/HANDOFF.md, .ai/STATUS.md, files.csv
- Deviation: none
