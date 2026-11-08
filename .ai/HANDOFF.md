# Old owner rules

Scanned Masonman1/PlanRabbit at f3a0e284. A rule is what the user sees, or what the gesture refuses to do. Current is the file in this repo that now owns that rule, or none.

## src/Workbench.Editor/SheetView.GeometryHover.cs

- While recording is off, a pointer within 8 view pixels of one stored edge paints a static orange dash on that one segment. The section stroke keeps its color. Current: src/Workbench.Editor/Paint/SheetView.PaintHover.cs
- A selected row keeps marching on that stroke. The orange dash stays at rest and is not the body stroke. Current: src/Workbench.Editor/Paint/SheetView.PaintSections.cs
- A point mark inside that same reach keeps the orange point. Current: src/Workbench.Editor/Paint/SheetView.PaintVertices.cs
- That mark does not also dash the edge. Current: src/Workbench.Editor/Paint/SheetView.PaintHover.cs
- The dash is not stored and is not hit-tested. Leaving the reach removes it. Current: src/Workbench.Editor/Paint/SheetView.PaintHover.cs
- Recording, a moving point drag, and an armed copy leave the segment undashed. Current: src/Workbench.Editor/Paint/SheetView.PaintHover.cs
- A legend press, and a pointer off the page, show no dash. Current: src/Workbench.Editor/Paint/SheetView.PaintHover.cs
- Zoom redraws the dash with the new 8-view-pixel reach. Current: src/Workbench.Editor/Paint/SheetView.PaintHover.cs
- The dash is one segment. An arc edge is the sweep. A box uses its four corners. A closed row returns to the first point. Current: src/Workbench.Editor/Paint/SheetView.PaintHover.cs
- Clearing the overlay drops the dash. It returns when the pointer is still on that edge. Current: src/Workbench.Editor/Paint/SheetView.PaintHover.cs

## src/Workbench.Editor/SheetView.GeometryPaint.cs

- While the linear arm is on and the open list has a point, those points and the edges between them paint. Nothing is written. An empty list draws no draft. Current: src/Workbench.Editor/Paint/SheetView.PaintDraft.cs
- Each draft vertex is an 8 view-pixel square. The fill is white. Current: src/Workbench.Editor/Paint/SheetView.PaintDraft.cs
- Hover on a draft point fills that square orange. The through-point uses that same square and is not a vertex. Current: none
- The draft stroke has no stored color. The marks are not hit-tested. Current: src/Workbench.Editor/Paint/SheetView.PaintDraft.cs
- Esc clears the arm and the open list, and the draft marks stay off. Current: src/Workbench.Editor/Tool/MainWindow.ToolDisarm.cs
- A rubber band runs from the last draft point to the page point a click would store. Off the sheet, the band stays off. The same point draws nothing. Current: none
- Freehand shows that open end as one line. Current: src/Workbench.Editor/Paint/SheetView.PaintDraft.cs
- A box with one corner shows the four sides of the rectangle out to that end. Current: src/Workbench.Editor/Paint/SheetView.PaintDraft.cs
- While a through-point is waiting, that open end is the arc and the straight band stays off. The pointer on the start is the full circle. A miss of the circle hides the arc. Current: src/Workbench.Editor/Paint/SheetView.PaintDraft.cs
- Snap on puts an orange marker on the vertex the click would use. A miss and Snap off remove it. The marker is not stored and not hit-tested. Current: none
- A bright red mark, the size of a selected vertex, sits on the crossing the click would use. It paints above the rubber band. A vertex inside the aperture, a miss, Snap off, and a dropped line remove it. Current: src/Workbench.Editor/Paint/SheetView.PaintDraft.cs
- The click and the band use one snap. A vertex inside the reach is first. Two guidelines that cross inside the reach are next. The rubber-band meeting an edge is next. The rubber-band meeting a guideline is next. Ortho is next. A guideline lock is next. The first one inside the reach wins. No winner leaves the pointer. Stored vertices, stored edges, open-draft vertices, and open-draft edges are candidates. One reach, in view pixels. Snap off, the point is the pointer. Current: src/Workbench.Editor/Snap/SheetView.SnapWinner.cs
- The snap list is the geometry the stroke just painted: stored sections, the open draft, and armed guidelines. A vertex or an edge that was not painted is not in the list. Snap off leaves the list empty. The winner still decides. Current: src/Workbench.Editor/Snap/SheetView.SnapCandidates.cs

## src/Workbench.Editor/SheetView.Geometry.cs

- A selected stored row paints a marching dash in that row's color. An unselected row stays solid. A selected edge joins that march. An unselected edge stays solid. Current: src/Workbench.Editor/Paint/SheetView.PaintSections.cs
- A missing or empty color draws no stroke. The name is not drawn. A row on another page is skipped. Current: none
- An arc edge paints the circular sweep. A sweep that cannot be measured draws the chord. The through-point is not added to the vertices. A box paints its four corners. Current: src/Workbench.Editor/Paint/SheetView.PaintSections.cs
- Every stored vertex paints one square. Hover and a selected point are flags on that square. The stroke paint is unchanged. Current: src/Workbench.Editor/Paint/SheetView.PaintVertices.cs
- Empty glass while the linear tool is not armed starts a selection window. The rectangle is not stored. Inside the slop it stays hidden. Past the slop it shows on the selection layer. Current: src/Workbench.Editor/Select/SheetView.GeometrySelectWindow.cs
- Release inside the slop is the click. Current: src/Workbench.Editor/Select/SheetView.GeometrySelectClick.cs
- Past the slop, release adds every row whose painted edge the window touches. Current: none
- Rows already selected stay. A miss leaves the set. The window does not replace. The rectangle is removed on release. Current: src/Workbench.Editor/Select/SheetView.GeometrySelectWindow.cs
- Shift on the window does not remove. Current: none
- A press on a mark or an edge does not start the window. Recording does not start it. The second press does not start it. Current: src/Workbench.Editor/Select/SheetView.GeometrySelectWindow.cs
- Reach is 8 view pixels. A plain click replaces the selection with that row. Recording does not select. Current: src/Workbench.Editor/Select/SheetView.GeometrySelectClick.cs
- Control adds that row and does not repeat an id already selected. Control on a miss leaves the set. Current: src/Workbench.Editor/Select/SheetView.GeometrySelectControlClick.cs
- Shift on a selected row removes it. Shift on a row that is not selected leaves the set. Shift on a miss leaves the set. Current: src/Workbench.Editor/Select/SheetView.GeometrySelectShiftClick.cs
- A miss with no Control or Shift clears the set. Current: src/Workbench.Editor/Select/SheetView.GeometrySelectClear.cs
- A vertex click stores that point. A box corner stores that corner. A through-point click stores the edge as an arc pick. An edge selects the row and clears the point. Current: none
- A vertex mark or a through-point mark starts a drag. The row does not have to be selected. The press selects that row and that point. Past the slop the point follows the pointer. Release inside the slop is the click and writes nothing. Recording does not start the drag. Current: none
- Snap on during that drag uses the nearest stored vertex or through-point inside the point-snap reach. The dragged point is not a target. Snap off leaves the pointer. The stored row waits for the release. Current: src/Workbench.Editor/Select/SheetView.GeometryVertexDrag.cs
- Release on a freehand or closed vertex stores that point. Release on a box corner stretches the box. The opposite corner stays, and the other two follow page X and page Y. A flat box leaves the row as it was. Release on a through-point stores that arc. A collapsed arc leaves the row as it was. Current: none
- While recording is off, a double-click on a vertex deletes that point. A freehand or closed row left with fewer than two points is removed. Current: src/Workbench.Editor/Select/SheetView.GeometryPointEdit.cs
- A box double-click becomes a closed row of the other three corners. A through-point double-click straightens that edge and the vertices stay. Current: none
- A double-click on an edge inserts the point projected onto that edge. A point on either end is refused. A point mark changes nothing. Current: src/Workbench.Editor/Select/SheetView.GeometryPointInsert.cs
- A box becomes a closed row of its four corners, with the new point on that side. Current: none
- A double-click that misses is left alone, so the page still fits. Current: src/Workbench.Editor/Page/PageFitPan.cs
- A double-click while recording finishes the section and does not keep an added point. A last point within the click slop of the point before it is dropped before that finish. A point past the slop stays. Current: src/Workbench.Editor/Record/SheetView.GeometryFinishClick.cs
- A box finish is that click's own path. Current: src/Workbench.Editor/Record/SheetView.GeometryRecordBox.cs
- Right-click a vertex, while recording is off, offers Delete point and Break. A miss opens nothing. Current: src/Workbench.Editor/Select/SheetView.GeometryContext.cs
- Break keeps the piece that starts at the original start selected. The other piece is not. Current: src/Workbench.Editor/Select/SheetView.GeometryContext.cs
- A through-point offers Delete point and Break, and both straighten the edge. The row does not split. Current: none
- Right-click an edge offers Add point, then Add arc point. A legend hit and recording open nothing. Current: src/Workbench.Editor/Select/SheetView.GeometryEdgeContext.cs
- Delete, while recording is off, removes every selected section. The selection clears. An empty selection leaves the rows. A text box keeps the key. Recording leaves the rows. Current: src/Workbench.Editor/Select/SheetView.GeometryDeleteKey.cs
- The last section of an instance removes that instance and its bag. Current: src/Workbench.Data/GeometryStore.DeleteSection.cs
- Rename keeps the Delete key. Current: none
- The page list is one row per instance that has a section on the open page. An instance with no section on this page is not listed. Current: src/Workbench.Editor/List/MainWindow.PageList.cs
- The page-list length is the sum of that instance's sections on this page. Current: src/Workbench.Editor/List/MainWindow.PageListLength.cs
- The summary is one row per instance in the job. Its length is the sum of that instance's sections on every page. Current: src/Workbench.Editor/List/MainWindow.SummaryList.cs
- Each list row shows the name, the color, and the length from the stored foot value. A takeoff item is not listed. Current: src/Workbench.Editor/List/ListRowFormat.cs
- A click on a list row selects every section of that instance on the open page. Recording does not change that selection. Current: src/Workbench.Editor/List/MainWindow.PageListSelect.cs
- While the linear arm is on, a list click makes the next finish a section of that instance. The page does not change. Current: src/Workbench.Editor/List/ListArmInstance.cs
- A double-click opens the instance sheet. The page does not change. Current: src/Workbench.Editor/List/ListOpenSheet.cs
- A guideline dwell uses stored vertices on the open page first, then a point on the open draft. A through-point is not a source. A box vertex is one of its four corners. An equal distance keeps the earlier point. A line, a box, and an arc arm the same way. Current: src/Workbench.Editor/Guide/SheetView.GeometryGuide.cs
- An open-draft vertex and an open-draft edge snap the same as a stored vertex and a stored edge. A straight edge is the segment between its points. Current: src/Workbench.Editor/Snap/SheetView.SnapWinner.cs
- A flagged edge is the sweep, not the chord. A flat box has no sides. A closed row includes the return to the first point. Current: none
- Esc returns the drawing layer to idle. Recording stops. The open draft drops. Finished rows stay. The selection clears. Nothing is written. Current: src/Workbench.Editor/Tool/MainWindow.ToolDisarm.cs

## src/Workbench.Editor/SheetView.GeometryArc.cs

- While the linear arm is on, the draft is freehand, and one vertex is already stored, A arms the next click as an arc through-point. That click is not a vertex. The click after it is the end. Current: src/Workbench.Editor/Record/SheetView.GeometryRecordArc.cs
- A box, an empty draft, a recording draw, and a through-point already waiting leave A alone. Current: src/Workbench.Editor/Record/SheetView.GeometryRecordArc.cs
- The measure card title is Arc while that through-point is armed or waiting. After the end is stored, the title returns to Freehand. The length uses the circular sweep. Current: none
- An end on the start finishes the full circle and finishes the section. Current: src/Workbench.Editor/Record/SheetView.GeometryRecordCircle.cs
- An end on the through-point, or a triple with no radius, leaves the through-point waiting and does not store the end. Current: none
- A through-point on the same page point as the last vertex is refused, and the next click stays armed as the through-point. Current: none
- Snap still applies on an arc click. The arc click stores the same point the rubber band ends on. Current: src/Workbench.Editor/Snap/SheetView.SnapWinner.cs
- An empty draft, a box, and the arm off drop the arc gesture. Stored rows stay. Current: src/Workbench.Editor/Record/SheetView.GeometryRecordArc.cs
- Dropping the last vertex drops an arc that ended on it, and drops a through-point that was waiting on it. Current: none

## src/Workbench.Editor/SheetView.GeometryAngle.cs

- While Ortho is on, the rubber-band end from the last draft point locks to 90 degrees, and to each checked 45, 30, or 15. More than one extra can be on. A tie stays on 90. Current: src/Workbench.Editor/Ortho/SheetView.Ortho.cs
- Within 5 degrees of a checked step, the end is the projection on that ray. Farther than 5 degrees, Ortho releases and the end is not that projection. Current: src/Workbench.Editor/Ortho/SheetView.Ortho.cs
- Ortho off leaves the lock unused, so the end stays on the pointer unless another hold takes it. Current: src/Workbench.Editor/Ortho/SheetView.Ortho.cs
- The first point does not take the angle. The pointer on the last draft point has no direction and does not lock. Current: src/Workbench.Editor/Ortho/SheetView.Ortho.cs
- A box click stores the same point the snap stores for a line. Ortho applies once the draft has a point. Current: src/Workbench.Editor/Snap/SheetView.SnapWinner.cs
- An arc click stores the same point the snap stores for a line. Ortho applies once the draft has a point. Current: src/Workbench.Editor/Snap/SheetView.SnapWinner.cs
- A check on 45, 30, or 15 moves the green line and the rubber band without waiting for a move. Unchecking an angle drops it. 90 stays on while Ortho is on. Current: none
- Page Y grows downward, so 90 degrees is page down. Current: src/Workbench.Editor/Ortho/SheetView.Ortho.cs

## src/Workbench.Editor/SheetView.GeometryGuide.cs

- Snap on arms up to two dashed guidelines for a line, a box, and an arc. They are not stored and not hit-tested. Ortho does not have to be on, and Ortho off does not drop them. Current: src/Workbench.Editor/Guide/SheetView.GeometryGuide.cs
- The pointer must stay on one vertex for 400 milliseconds before a line arms. A different vertex, or a pointer outside the aperture, starts the wait over. A miss leaves the lines that are already armed. Current: src/Workbench.Editor/Guide/SheetView.GeometryGuide.cs
- The cap is two. The same vertex does not add a second line. A third new vertex replaces the older origin. The same vertex does not arm again until the pointer leaves it. Current: src/Workbench.Editor/Guide/SheetView.GeometryGuide.cs
- A click stores its point and the lines drop. An empty draft can still draw a line. A page change drops the origins. Current: none
- Snap off clears the guideline list. Ortho off does not drop a guideline. Ortho on does not require one. A box and an arc keep a guideline the same as a line. Current: src/Workbench.Editor/Guide/SheetView.GeometryGuide.cs
- A line runs both directions through its origin at the nearest checked angle. 90 is on. Each checked extra aims with it. The line is green within 5 degrees and black past that. A line is omitted while the pointer sits on its origin. The pointer on the origin has no direction. Current: none
- A vertex inside the reach wins the click. Two green lines that cross inside the reach are next. The rubber-band meeting an edge is next. The rubber-band meeting a guideline is next. Ortho is next. A guideline lock holds the point on that line when the lock is inside the reach. Current: src/Workbench.Editor/Snap/SheetView.SnapWinner.cs
- Two green lines that miss the aperture keep the nearer projection. An equal distance keeps the older origin. Parallel lines do not meet. Current: none
- An open-draft edge is a rubber-band meeting, the same as a stored edge. Snap off returns the pointer. Current: src/Workbench.Editor/Snap/SheetView.SnapWinner.cs
- Guidelines off leaves the rubber-band meeting and drops the line meeting. Ortho off leaves the ray meeting. A box, the first point, and an arc click do not take the ray. A meeting behind the last draft point is not on the ray. Current: src/Workbench.Editor/Guide/SheetView.GeometryGuideLock.cs
- The red mark paints the two-line crossing, then the ray meeting. A vertex inside the aperture, and a stored-edge meeting, leave that red mark off. The stored-edge meeting uses the orange marker. Current: none

## src/Workbench.Editor/SheetView.GeometryDrawGuide.cs

- Snap on, a line, a box, and an arc arm dashed guidelines from a stored vertex on the page and from a point on the open draft. A through-point is not a source. The pointer must stay on that vertex for 400 milliseconds. Leaving the aperture, or a different nearest vertex, starts the wait over. Current: src/Workbench.Editor/Guide/SheetView.GeometryGuide.cs
- Snap off drops every armed guideline. Ortho off does not drop one. Ortho on does not require one. Current: src/Workbench.Editor/Guide/SheetView.GeometryGuide.cs
- The cap is two. The same vertex does not arm again until the pointer leaves it. Current: src/Workbench.Editor/Guide/SheetView.GeometryGuide.cs
- A click drops the lines and leaves that latch. Current: none
- Black is off the increment. Green is within 5 degrees. Both directions run through the origin. A green line locks the pointer. A black line does not. Current: none
- A crossing paints a bright red mark the size of a selected vertex. A green line crossed with a finished stroke uses that same mark. The mark is not stored and not hit-tested. It drops when the grab ends or the lines drop. Current: none
- A vertex inside the reach wins over a crossing. A crossing wins over the rubber-band meeting an edge. An open-draft point or edge is a target, the same as a stored one. Inside that edge step the nearer meeting stays. An equal distance keeps the earlier edge. Current: src/Workbench.Editor/Snap/SheetView.SnapWinner.cs
- Parallel lines, and a meeting behind the draft vertex, are not a grab. Current: src/Workbench.Editor/Guide/SheetView.GeometryGuideLock.cs
- Before the first vertex, a green line is that same full line. A box keeps its own corner. An arc click, a vertex, and Snap off leave the extra-angle lock alone. Current: none
- The rubber band redraws onto the meeting, and the measure card follows that point. Current: none

## src/Workbench.Editor/SheetView.GeometryDrawCard.cs

- While recording, the measure card is on the sheet. It is not hit-tested and not stored. Current: src/Workbench.Editor/Paint/SheetView.MeasureCard.cs
- The title is the draw kind. Current: src/Workbench.Editor/Paint/SheetView.MeasureCard.cs
- The rows are the linear total, the segment count, the point count, and the section count. Length is included once a draft point exists. Current: none
- While the linear tool is armed and the pointer is on the sheet, the card follows the pointer. Current: src/Workbench.Editor/Paint/SheetView.MeasureCard.cs
- A pointer that is not yet on the sheet leaves the card in the corner until the pointer moves. Recording off leaves a refresh where the card already sits. Current: none
- Finished rows and the open draft are drawn in the instance color. Current: none
- While a freehand draft has a point, a line follows from the last point. While a box has one corner, the four sides follow to the pointer. That edge is not stored. Current: src/Workbench.Editor/Paint/SheetView.PaintDraft.cs

## src/Workbench.Editor/SheetView.DrawCard.Paint.cs

- Recording off hides the card. Current: src/Workbench.Editor/Paint/SheetView.MeasureCard.cs
- The page scale formats the linear total. A missing page is an unset scale. Current: src/Workbench.Editor/Paint/SheetView.MeasureCard.cs
- The pointer used for that length is the page point a click would store. Length is absent until the draft has one point. Current: none
- The card shows at the pointer when the pointer is already on the sheet. Current: src/Workbench.Editor/Paint/SheetView.MeasureCard.cs
- Otherwise the card sits in the corner until the pointer moves. Current: none

## src/Workbench.Domain/DrawInstance.Edit.cs

- Delete point is offered on a right-clicked vertex. Current: src/Workbench.Editor/Select/SheetView.GeometryContext.cs
- Recording, a mark that is not selected, and a pick that is not a stored point change nothing. Current: none
- A freehand or closed row with fewer than two points left is removed. Current: src/Workbench.Editor/Select/SheetView.GeometryPointEdit.cs
- Three or more stay the same kind. The deleted mark leaves the selection. Current: none
- A box becomes a closed row of the other three corners, in corner order, and stays. The deleted corner leaves the selection. Current: none
- A through-point removes that arc and leaves the straight edge. The vertices stay. Current: none
- A stored vertex drops the arcs on the edges that met there. An arc on any other edge stays. An edge after that vertex moves back one. The edge from the last point back to the first is one of those edges. Current: none
- A double-click on the point mark selects it and deletes it. A double-click on an edge, an empty click, and recording change nothing. Current: src/Workbench.Editor/Select/SheetView.GeometryPointEdit.cs
- Delete of a selected row removes every selected row. An empty selection changes nothing. Current: src/Workbench.Editor/Select/SheetView.GeometryDeleteKey.cs
- A selected point, with no selected row, is deleted as a point. Current: none
- A double-click on an edge inserts the point projected onto that edge. The row is selected. A point mark, an empty click, and recording change nothing. Current: src/Workbench.Editor/Select/SheetView.GeometryPointInsert.cs
- A point on either end of the edge is refused and the row stays. Current: src/Workbench.Editor/Select/SheetView.GeometryPointInsert.cs
- A freehand edge gains that vertex between its ends and stays freehand. A closed row stays closed, including an insert on the edge from the last point back to the first. The new vertex is stored once. Current: none
- A box becomes a closed row of its four corners, and the point is inserted on that side. Current: none
- An arc edge shortens. The new point and the nearer end are a straight edge. The other side keeps the arc. An equal distance uses the start. Current: src/Workbench.Editor/Select/SheetView.GeometryPointInsert.cs
- Add arc point is offered on a right-clicked edge. A point on either end is refused. Current: src/Workbench.Editor/Select/SheetView.GeometryEdgeContext.cs
- That edge becomes the circular arc from its start through that point to its end. The vertices stay. The through-point is not another vertex. A box becomes a closed row of its four corners, and that side becomes the arc. A collinear point that is not on the open chord is refused. A through-point on the open chord is set clockwise off the chord by a quarter of the chord. Recording and an edge that is not selected change nothing. Current: none
- Break replaces an interior point with two open pieces. Both include that point. No new point is stored. A piece with fewer than two points is refused and the row stays. Current: src/Workbench.Editor/Select/SheetView.GeometryContext.cs
- The piece that still begins at the original start stays selected. The other piece is not. Recording and a mark that is not selected change nothing. Current: none
- Break on a through-point removes that arc and leaves the straight edge. The row does not split. Current: none
- Break on a box becomes a closed row of its four corners, then splits at the chosen corner. A closed row splits the same way, and the edge back to the first point stays on the piece that still contains it. Current: none

## src/Workbench.Domain/DrawInstance.Move.cs

- While recording is off, releasing a drag moves one stored point. Recording and a pick that is not a stored point change nothing. Current: src/Workbench.Editor/Select/SheetView.GeometryVertexDrag.cs
- A box corner keeps one box. The opposite corner stays, and the sides stay on page X and page Y. A flat box is refused and the box stays. Current: src/Workbench.Editor/Select/SheetView.GeometryVertexDrag.cs
- A through-point moves on that arc. The vertices stay. A collapsed arc is refused and is not stored. Current: none
- An arc start or end moves that vertex. That arc reshapes and its through-point stays. A collapsed arc is refused and the row stays. Current: none
- A freehand or closed vertex moves that point. The edges that meet there move. Every other point stays. Current: src/Workbench.Editor/Select/SheetView.GeometryVertexDrag.cs
- Moving every selected row uses the same page-pixel delta, while recording is off. The press has to land on a point or an edge of a row that is already selected. A point wins over an edge. An unselected point or edge changes nothing. Every stored point and every through-point of each selected row shifts. The kind stays. A box stays a box. A closed row stays closed. An unselected row stays where it is. A miss changes nothing. A delta of zero leaves the rows. A delta outside the page-pixel range changes nothing. Current: src/Workbench.Editor/Select/SheetView.GeometrySectionMove.cs

## Paste

- Paste into the same instance adds a section to that instance. Current: src/Workbench.Editor/Paste/SheetView.GeometryPasteSame.cs
- Paste as a new instance copies the bag so it can diverge, and adds the section to that new instance. Current: src/Workbench.Editor/Paste/SheetView.GeometryPasteNew.cs
- A left click pastes and drops the ghost. The app is idle. Current: src/Workbench.Editor/Paste/SheetView.GeometryPasteClick.cs
- Ctrl held on that click pastes and keeps the ghost armed. Current: src/Workbench.Editor/Paste/SheetView.GeometryPasteClick.cs
- Ctrl+V does not paste. Current: src/Workbench.Editor/Paste/SheetView.GeometryPasteKey.cs
- Esc drops the ghost and writes nothing. Current: src/Workbench.Editor/Paste/SheetView.GeometryPasteCancel.cs
- Ctrl+C captures the selected section from the same store the other writes use. Current: src/Workbench.Editor/Paste/CopyDialog.cs
- Ctrl+C copies the selected section itself. Current: src/Workbench.Editor/Paste/CopyDialog.cs
- An armed paste survives a page change. The ghost stays. The click pastes on the page that is shown. Current: src/Workbench.Editor/Paste/SheetView.GeometryPastePage.cs
- An armed paste survives a tab change. The ghost stays. The click pastes on the page that tab shows. Current: src/Workbench.Editor/MainWindow.Tabs.Paste.cs
- The page you left does not gain the section. Current: src/Workbench.Editor/Paste/SheetView.GeometryPastePage.cs
- An armed paste survives into a second window of the same job. The ghost follows. The click pastes on the page that window shows. Current: src/Workbench.Editor/MainWindow.Tabs.Paste.cs
- The window you left does not gain the section. Current: src/Workbench.Editor/Paste/SheetView.GeometryPastePage.cs
- Paste to a page with no scale is refused. The ghost stays. Nothing is written. Current: src/Workbench.Editor/Paste/SheetView.GeometryPasteClick.cs
- Paste to a page whose scale is not the source page's scale is refused. The ghost stays. Nothing is written. Current: src/Workbench.Editor/Paste/SheetView.GeometryPasteClick.cs
- The same scale still pastes. Current: src/Workbench.Editor/Paste/SheetView.GeometryPasteClick.cs

## src/Workbench.Editor/Tool/MainWindow.ToolArm.cs

- Clicking Linear on a page with no scale does not arm the tool. Arc and Box record only while that tool is armed, so they do not start. Current: src/Workbench.Editor/Tool/MainWindow.ToolArm.cs

## Packet

- One file owns the snap candidates. The list is the geometry the stroke just drew.
- Files: src/Workbench.Editor/Snap/SheetView.SnapCandidates.cs, src/Workbench.Editor/Paint/SheetView.PaintDraft.cs, src/Workbench.Editor/Paint/SheetView.PaintSections.cs, src/Workbench.Editor/Guide/SheetView.GeometryGuide.cs, files.csv, .ai/HANDOFF.md, .ai/STATUS.md
- Deviation: none
