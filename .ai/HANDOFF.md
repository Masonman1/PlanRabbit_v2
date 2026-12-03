Success: Add extension points so area, count, grid, and markup tools can later supply a ghost and a commit action without touching the mode owner or the overlay foundation. No new tools yet. No behavior change for linear.
Files: src/Workbench.Editor/Page/SheetView.Mode.cs, src/Workbench.Editor/Page/SheetView.Overlay.cs, src/Workbench.Editor/Page/SheetView.ToolExtension.cs, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- RegisterToolExtension is the only registration. It stores one ghost painter and one commit. Nothing calls it yet.
- OnModeMouseMove calls MoveToolGhost once. PaintOverlay calls PaintToolGhost once, and that invokes the painter. Enter and a double-click call CommitToolExtension, the only commit call.
- Linear does not register. ApplyRecordPointer, FinishLinearDraft, and PaintDraft stay its path.
