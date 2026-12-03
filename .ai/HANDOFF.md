Success: Crosshair and rubber-band track the mouse on the overlay with no lag and no stored-layer invalidate. Mouse move updates only the overlay visual. No behavior change.
Files: src/Workbench.Editor/Paint/SheetView.Crosshair.cs, src/Workbench.Editor/Page/SheetView.Overlay.cs, src/Workbench.Editor/Page/SheetView.Mode.cs, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- Crosshair paints in PaintOverlay. The page transform is inverted so the lines stay one view pixel.
- Mouse move sets _liveMove. QueueStoredPicture then skips the stored catch and only calls RefreshDraggedSection.
- ApplyRecordPointer still invalidates _pageStroke. That is the overlay visual.
