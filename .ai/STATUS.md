Last completed: Introduce layered visuals. A stored-geometry visual paints only when stored data changes. An overlay visual owns live non-stored items (crosshair, rubber-band, snap marker). Mouse move invalidates only the overlay, never the stored visual. No behavior change yet — prove the separation.
Next allowed: wait for Jim
Files: src/Workbench.Editor/Page/SheetView.PageStroke.cs, src/Workbench.Editor/Page/SheetView.Overlay.cs, src/Workbench.Editor/Paint/SheetView.PaintSections.cs, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: Marching ants and a live-dragged section paint on the overlay, so they draw above other stored strokes.
