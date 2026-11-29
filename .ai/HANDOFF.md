Success: Split SheetView.Overlay.cs so each new file holds one concern. No behavior change.
Files: src/Workbench.Editor/Paint/SheetView.Overlay.cs, src/Workbench.Editor/Paint/SheetView.Overlay.Sync.cs, src/Workbench.Editor/Paint/SheetView.Overlay.Hit.cs, src/Workbench.Editor/Paint/SheetView.Overlay.Tint.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- SheetView.Overlay.cs is gone. The three files are one SheetView partial. Private members stay visible across them.
- Sync and register, including OverlayView and _overlayViews, stay on SheetView.Overlay.Sync.cs. HitOverlay reads that list.
- TintOverlay, TryOverlayColor, and OverlayOpacity stay on SheetView.Overlay.Tint.cs. OverlayCache still calls TintOverlay and TryOverlayColor.
