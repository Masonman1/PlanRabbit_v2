Success: Restore the tool-extension points removed by the geometry cleanup. Re-add SheetView.ToolExtension.cs and the call sites in Mode and Overlay exactly as they were in Packet 17. No new tools. No behavior change for linear. No other changes.
Files: src/Workbench.Editor/Page/SheetView.ToolExtension.cs, src/Workbench.Editor/Page/SheetView.Mode.cs, src/Workbench.Editor/Page/SheetView.Overlay.cs, files.json, .ai/STATUS.md, .ai/HANDOFF.md
Deviation: none
Notes for next session:
- Nothing calls RegisterToolExtension, so Enter and double-click still finish linear through Stop().
- OnModeMouseMove stays collapsed and only added MoveToolGhost.
- PaintLiveSection, PaintMarchingAnts, and PaintHover stay in PaintOverlay.
