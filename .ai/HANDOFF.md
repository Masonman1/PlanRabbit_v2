# Draw-layer wiring

Old tree: Masonman1/PlanRabbit commit f3a0e284, the 2026-10-25 draw-caller audit.
Current tree: commit 3300713.
Each row is the gesture. The old column is the method that handled it. The current column is the method in this tree, or none.

## Map

### arm
- Gesture: arm
- Old caller: `src/Workbench.Editor/SheetView.Geometry.cs` `OnGeometryLinearClick`
- Current method: `src/Workbench.Editor/Tool/SheetView.GeometryDraftKind.cs` `ArmLinearDraft`
- Wired: yes

### freehand click
- Gesture: freehand click
- Old caller: `src/Workbench.Editor/SheetView.GeometryClick.cs` `OnGeometryDraftClick`
- Current method: `src/Workbench.Editor/Record/SheetView.GeometryRecordClick.cs` `GeometryRecordClick`
- Wired: partial
- Gap: `GeometryRecordClick` appends the page point, and `PaintDraft` draws a line once a second point exists.

### rubber-band
- Gesture: rubber-band
- Old caller: `src/Workbench.Editor/SheetView.GeometryPaint.cs` `PlaceGeometryDraftBand`
- Current method: `src/Workbench.Editor/Record/SheetView.GeometryRecordMove.cs` `GeometryRecordMove`
- Wired: partial
- Gap: `GeometryRecordMove` stores one `RubberBandEnd` for freehand and clears it when the kind is Box. `PaintDraft` draws that one line.

### finish
- Gesture: finish
- Old caller: `src/Workbench.Editor/SheetView.GeometryFinish.cs` `OnGeometryDraftFinishClick`
- Current method: `src/Workbench.Editor/Record/SheetView.GeometryFinishClick.cs` `GeometryFinishClick`
- Wired: partial
- Gap: `GeometryFinishClick` copies `Draft.Points` and leaves `EdgeFlags` empty. `FreehandFinishOpen` returns before a box or a draft whose `_arcEnds` set is non-empty.

### Esc
- Gesture: Esc
- Old caller: `src/Workbench.Editor/SheetView.Geometry.cs` `ApplyDrawingIdle`
- Current method: `src/Workbench.Editor/Record/SheetView.GeometryRecordCancel.cs` `GeometryRecordCancel`
- Wired: partial
- Gap: `OnToolDisarmKey` calls `GeometryRecordCancel`, which clears `ArmedToolId` and replaces `Draft`. `Selection` stays.

### select
- Gesture: select
- Old caller: `src/Workbench.Editor/SheetView.Geometry.cs` `ApplyGeometryClick`
- Current method: `src/Workbench.Editor/Select/SheetView.GeometrySelectClick.cs` `GeometrySelectClick`
- Wired: partial
- Gap: A plain click replaces `Selection` with the nearest section and clears it on a miss. The click does not store a vertex index.

### control-click
- Gesture: control-click
- Old caller: `src/Workbench.Editor/SheetView.Geometry.cs` `ApplyGeometryClick`
- Current method: `src/Workbench.Editor/Select/SheetView.GeometrySelectControlClick.cs` `GeometrySelectControlClick`
- Wired: yes

### shift-click
- Gesture: shift-click
- Old caller: `src/Workbench.Editor/SheetView.Geometry.cs` `ApplyGeometryClick`
- Current method: `src/Workbench.Editor/Select/SheetView.GeometrySelectShiftClick.cs` `GeometrySelectShiftClick`
- Wired: yes

### window select
- Gesture: window select
- Old caller: `src/Workbench.Editor/SheetView.GeometryWindow.cs` `ApplyGeometryWindowHits`
- Current method: `src/Workbench.Editor/Select/SheetView.GeometrySelectWindow.cs` `GeometrySelectWindow`
- Wired: partial
- Gap: The release adds each section that has a vertex inside the rectangle. Shift does not remove a hit, and the drag paints no rectangle.

### hover
- Gesture: hover
- Old caller: `src/Workbench.Editor/SheetView.GeometryHover.cs` `OnGeometryHoverMove`
- Current method: none
- Wired: no
- Gap: No sheet method paints the mark or the edge under the pointer.

### vertex drag
- Gesture: vertex drag
- Old caller: `src/Workbench.Editor/SheetView.Geometry.cs` `ReleaseGeometryDrag`
- Current method: `src/Workbench.Editor/Select/SheetView.GeometryVertexDrag.cs` `GeometryVertexDrag`
- Wired: partial
- Gap: Mouse-up writes the selected vertex. The move does not paint that vertex at the pointer.

### insert
- Gesture: insert
- Old caller: `src/Workbench.Editor/SheetView.Geometry.cs` `EditGeometryOnDoubleClick`
- Current method: `src/Workbench.Editor/Select/SheetView.GeometryPointInsert.cs` `GeometryPointInsert`
- Wired: yes

### delete
- Gesture: delete
- Old caller: `src/Workbench.Editor/SheetView.Geometry.cs` `OnGeometryDeleteKey`
- Current method: `src/Workbench.Editor/Select/SheetView.GeometryDeleteKey.cs` `GeometryDeleteKey`
- Wired: yes

### scale
- Gesture: scale
- Old caller: `src/Workbench.Editor/MainWindow.Sheet.cs` `OnScalePresetClick`
- Current method: `src/Workbench.Editor/Scale/ScalePresets.cs` `ApplyScalePreset`
- Wired: yes

### page show
- Gesture: page show
- Old caller: `src/Workbench.Editor/SheetView.xaml.cs` `ShowPage`
- Current method: `src/Workbench.Editor/MainWindow.Tabs.Load.cs` `ShowPageOnActiveTab`
- Wired: yes

### summary refresh
- Gesture: summary refresh
- Old caller: `src/Workbench.Editor/MainWindow.Takeoff.cs` `ShowSummaryItems`
- Current method: `src/Workbench.Editor/List/MainWindow.SummaryList.cs` `SummaryList`
- Wired: no
- Gap: Nothing calls `SummaryList`. `ReloadInstanceLists` fills the page list.

### paste
- Gesture: paste
- Old caller: `src/Workbench.Editor/SheetView.Geometry.cs` `TryGeometryPasteKey`
- Current method: `src/Workbench.Editor/Paste/SheetView.GeometryPasteKey.cs` `GeometryPasteKey`
- Wired: yes

### guidelines
- Gesture: guidelines
- Old caller: `src/Workbench.Editor/SheetView.GeometryGuide.cs` `NoteGeometryGuideDwell`
- Current method: `src/Workbench.Editor/Guide/SheetView.GeometryGuide.cs` `GeometryGuide`
- Wired: partial
- Gap: `TryGuideVertex` arms inside 10 page pixels. `GeometryGuideLock` locks inside 8 page pixels.

### ortho
- Gesture: ortho
- Old caller: `src/Workbench.Editor/SheetView.GeometryAngle.cs` `TryGeometryAngleLock`
- Current method: `src/Workbench.Editor/Ortho/SheetView.Ortho.cs` `Ortho`
- Wired: partial
- Gap: `Ortho` locks the 90-degree step when `OrthoOn` is set. Nothing assigns `Angle45`, `Angle30`, or `Angle15`.

### snap
- Gesture: snap
- Old caller: `src/Workbench.Editor/SheetView.GeometrySnap.cs` `TryGeometrySnapAt`
- Current method: `src/Workbench.Editor/Record/SheetView.GeometryRecordClick.cs` `TrySnapVertex`
- Wired: partial
- Gap: `TrySnapVertex` uses 8 view pixels. `SnapCrossing` and `SnapEdge` use 8 page pixels. `SheetView.Snap.cs` `Snap` has no caller.

### arc
- Gesture: arc
- Old caller: `src/Workbench.Editor/SheetView.GeometryArc.cs` `TryTakeGeometryArcClick`
- Current method: `src/Workbench.Editor/Record/SheetView.GeometryRecordArc.cs` `GeometryRecordArc`
- Wired: partial
- Gap: `GeometryRecordArc` appends the through point and the end. `RememberArcEnd` stores the index in `_arcEnds`. No edge flag is written.

### box
- Gesture: box
- Old caller: `src/Workbench.Editor/SheetView.GeometryClick.cs` `OnGeometryDraftClick`
- Current method: `src/Workbench.Editor/Record/SheetView.GeometryRecordBox.cs` `GeometryRecordBox`
- Wired: partial
- Gap: `GeometryRecordBox` stores two corners and does not write a section. `PaintDraft` draws the line between those corners.

### typed line
- Gesture: typed line
- Old caller: `src/Workbench.Editor/SheetView.GeometryAddLine.cs` `PlaceGeometryAddLine`
- Current method: `src/Workbench.Editor/Record/SheetView.GeometryRecordTyped.cs` `GeometryRecordTyped`
- Wired: partial
- Gap: `GeometryRecordTyped` adds the dialog distance as page pixels along the angle. The page scale is not applied.

### circle
- Gesture: circle
- Old caller: `src/Workbench.Editor/SheetView.GeometryArc.cs` `TryStoreGeometryArcEnd`
- Current method: `src/Workbench.Editor/Record/SheetView.GeometryRecordCircle.cs` `GeometryRecordCircle`
- Wired: partial
- Gap: `GeometryRecordCircle` appends the start point and sets `_circleClosed`. It does not write a section or an edge flag.

## Dead calls

Methods under `src/Workbench.Editor` in Record, Select, Guide, Paint, Paste, Ortho, and Scale that nothing calls:

- `src/Workbench.Editor/Select/SheetView.GeometrySelectClear.cs` `GeometrySelectClear`
- `src/Workbench.Editor/Paste/MainWindow.Duplicate.cs` `Duplicate()`

`Duplicate(GeometryInstance)` is called only from `Duplicate()`.

## Called and incomplete

A method runs. The paint or the store does not match the gesture.

- `src/Workbench.Editor/Record/SheetView.GeometryRecordArc.cs` `GeometryRecordArc`. The through point and the end are appended. `_arcEnds` holds the end index. No edge flag is written.
- `src/Workbench.Editor/Record/SheetView.GeometryRecordBox.cs` `GeometryRecordBox`. Two corners are stored. `PaintDraft` paints the line between them.
- `src/Workbench.Editor/Paint/SheetView.PaintDraft.cs` `PaintDraft`. Draft points are drawn as lines. The vertex squares are drawn by `PaintVertices` for `Sections` only.
- `src/Workbench.Editor/Guide/SheetView.GeometryGuideLock.cs` `GeometryGuideLock`. The lock distance is `GuideLockPixels` (8) on page X and page Y.
- `src/Workbench.Editor/Record/SheetView.GeometryRecordCircle.cs` `GeometryRecordCircle`. The start point is appended and `_circleClosed` is set. The section and the edge flag are not written.
- `src/Workbench.Editor/Record/SheetView.GeometryRecordTyped.cs` `GeometryRecordTyped`. The dialog distance is added in page pixels.
- `src/Workbench.Editor/Snap/SheetView.SnapCrossing.cs` `SnapCrossing`. The crossing test is 8 page pixels.
- `src/Workbench.Editor/Snap/SheetView.SnapEdge.cs` `SnapEdge`. The edge meeting test is 8 page pixels.
- `src/Workbench.Editor/Guide/SheetView.GeometryGuide.cs` `GeometryGuide`. `TryGuideVertex` arms a vertex inside 10 page pixels.
- `src/Workbench.Editor/Select/SheetView.GeometryVertexDrag.cs` `GeometryVertexDrag`. Mouse-up writes the vertex. The drag does not paint it at the pointer.
- `src/Workbench.Editor/Select/SheetView.GeometrySelectWindow.cs` `GeometrySelectWindow`. The release adds sections. The drag paints no rectangle.
