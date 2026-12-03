Success: Introduce layered visuals. A stored-geometry visual paints only when stored data changes. An overlay visual owns live non-stored items (crosshair, rubber-band, snap marker). Mouse move invalidates only the overlay, never the stored visual. No behavior change yet — prove the separation.
Files: src/Workbench.Editor/Page/SheetView.PageStroke.cs, src/Workbench.Editor/Page/SheetView.Overlay.cs, src/Workbench.Editor/Paint/SheetView.PaintSections.cs, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: Marching ants and a live-dragged section paint on the overlay, so they draw above other stored strokes.
Notes for next session:
- _pageStroke is the overlay. InvalidateOverlay is what PreviewMouseMove calls, and it does not touch _storedGeometry. CatchStoredPicture is the only _storedGeometry.InvalidateVisual.
- Stored repaints when points, flags, closed, selection, line width, ink, hidden, view scale, or vertex-drag ownership change. Pan copies the page transform onto the stored visual and does not invalidate it.
- PaintDraft (rubber band, guidelines, snap marker), vertex squares, hover, the select window, and marching ants paint on the overlay. Crosshair still paints on CrosshairMarks and invalidates only that element.
