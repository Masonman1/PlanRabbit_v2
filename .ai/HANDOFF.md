# Handoff

Read-only inventory of the old repo at C:\PlanRabbit against outline.csv. No source file in this repo was changed. No code is proposed.

Each line is one behavior. The end of the line is the matching outline ID, or missing.

## Gesture

- The Linear button opens a pick of the default linear tool, then custom linear tools by name. Cancel leaves the tool that was already armed and writes nothing. — missing
- Choosing a tool from that pick sets the armed tool and starts a new draft. Nothing is written until the first finish. — TOOL-01
- Left-click on the sheet while the linear tool is armed adds one point to the open draft. The second press of a double-click does not add another point. — REC-01
- A click on the legend, or a click off the page, adds no point. — missing
- Pointer move while recording draws the rubber-band from the last point to the point a click would store. Off the sheet, the band is hidden. The same point draws nothing. — REC-02
- Freehand rubber-band is one line. A box with one corner draws the four sides out to that point. While an arc point is waiting, the band is the arc, and the pointer on the start is a full circle. — missing
- Double-click or Enter finishes the draft and writes one section. The tool stays armed, so the next finish is another section of the same instance. — REC-03
- Fewer than two points writes nothing and leaves the draft open. A failed write leaves the draft. A waiting arc point is not stored. — missing
- Double-click drops one last point that sits within 5 view pixels of the point before it, unless that point ends an arc. Enter does not drop that point. A double-click on the legend does not finish. — missing
- Freehand and Box, while the tool is armed, set the draft kind and drop the open points. The tool stays armed. — missing
- A box stores the first click as one corner. The next click stores the opposite corner and finishes. A flat box is refused: the opposite corner is dropped and the start stays open. — missing
- Releasing the left button more than 5 view pixels from the press finishes the draft. Inside 5 view pixels the release is only the click. A flat box, or a freehand drag that repeats the last point, stays open. — missing
- Press A, with no other key, while the draft is freehand and at least one vertex is stored. The next click is an arc through-point, not a vertex, and the click after that is the end. An end on the start stores a full circle and finishes. A refused through-point or a refused end leaves the gesture waiting. Snap still applies. The angle lock does not. A box, an empty draft, and a through-point already waiting leave the key alone. — missing
- An arrow key, with no other key, opens Add Line while the draft is freehand and at least one point is stored. OK adds one point from the last point by the typed distance and angle. Offset moves the last point and adds none. Cancel, an empty distance, and a page with no scale store nothing. — missing
- Esc, while a text box is not focused and Rename is not open, disarms the tool and drops the open draft with no write. The tool stays off. — REC-04, TOOL-02
- Esc also clears the section selection, cancels an armed paste, and clears the current instance so the next arm starts a new one. An idle Esc changes nothing. — missing
- Stop clears the current instance and writes nothing. Stored sections stay. The open draft points are not removed. The next new arm starts a new instance. — missing
- A page change leaves the current instance, so a finish on the new page is another section of it. — missing
- While the tool is armed, a click on a page-list or summary-list row makes the next finish a section of that instance. Esc, Stop, and the next arm start a new one. — missing
- A left-click on a section selects only that section. A plain click replaces the set. An edge click clears the active point. — SEL-01
- A vertex click within 8 view pixels also stores that point. A through-point stores the arc, not a vertex. A box corner is one of the four corners. The section does not have to be selected already. — missing
- Control-click on a section adds it. An id already selected is not repeated. — SEL-02
- Shift-click removes a section that is already selected. Shift on a section that is not selected leaves the set. Shift together with Control removes. — SEL-03
- A click on empty sheet clears the selection. Control or Shift on empty sheet leaves the selection. — missing
- Hover on a vertex, a through-point, or an edge does not select. — missing
- Left-drag on empty glass, while the linear tool is not armed, past 5 view pixels, adds the sections the window crosses. Sections already selected stay. A miss leaves the set. Shift on that window does not remove. The window does not start on a mark, an edge, a double-click, or while the tool is recording a draft. — SEL-04
- While the linear tool is armed, a left press on empty glass can still open a selection window. Nothing selected replaces the set. Rows already selected are added. Control adds. Shift removes. A miss leaves the set. Release inside 5 view pixels is the draft click. — missing
- Delete removes every selected section. The last section of an instance removes that instance and its bag. The selection clears. An empty selection, a text box, Rename, and an open draft do nothing. The Delete button under the list does the same. — SEL-05
- Drag a vertex past 5 view pixels and release to store the new point. Release inside 5 view pixels writes nothing. Snap on uses the nearest stored vertex or through-point within 10 view pixels, and the dragged point is not a target. A box corner keeps the opposite corner fixed, and a flat box is refused. A through-point drag reshapes only that arc, and a collapsed arc is refused. — missing
- Alt and a left drag on a section that is already selected move every selected section by the same page-pixel amount, including every through-point. Release inside 5 view pixels writes nothing. A press that is not on the selection does nothing. — missing
- Double-click a vertex, while no paste is armed, deletes that point. A section left with fewer than two points is removed. A box becomes a closed shape of the other three corners. Double-click a through-point straightens that edge. Double-click an edge inserts a point, and a box becomes a closed shape with the new point on that side. — missing
- Right-click a vertex or a through-point and choose Delete point or Break. Break splits the section into two pieces that share that point. The piece that keeps the original start stays selected. The other piece is not selected. A box becomes two freehand pieces split at that corner. Break on a through-point only straightens the edge. Right-click an edge and choose Add point or Add arc point. A miss, the legend, an open draft, and an armed paste open nothing. — missing
- Snap is its own switch and starts on. When it is on, a click within 10 view pixels of a vertex lands on that vertex. A through-point is not a target. A box uses its four corners. The middle of an edge is not a vertex. An equal distance keeps the earlier point. Snap off stores the pointer. A vertex on another page is skipped. — SNAP-01
- If no vertex is inside that range, two green guidelines that cross inside it store the crossing. — missing
- If that crossing is not used, the rubber-band or a green guideline that meets a stored edge inside the range stores that meeting. The nearer meeting wins. Guidelines off keeps the rubber-band meeting and drops the line meeting. Snap off skips the meeting. — missing
- The click is chosen in this order: a vertex, two green lines, a stored-edge meeting, then a green line meeting the ortho ray. — missing
- Ortho starts on. It locks the rubber-band to 90 degrees and any checked extra angle, 45, 30, or 15, when the pointer is within 5 degrees of that angle. A tie stays on 90. Ortho off leaves the pointer. The first point, a box, and an arc click do not take the lock. — ORTHO-01
- Guidelines start on and are a separate switch. They arm after a 400 ms dwell on a vertex while a linear freehand or box draft is open and Guidelines is on. The cap is two. A third vertex replaces the older line. The same vertex does not arm again until the pointer leaves it. Leaving the snap range, or moving to another vertex, starts the wait over. Snap off does not drop lines that are already armed. — GUIDE-01
- A green line locks the pointer onto that line. Before the first point, the start lands on that line. A black line does not lock the pointer. A click drops the armed lines. — GUIDE-02
- A guideline is green when the pointer is within 5 degrees of a checked angle, and black when it is farther. 90 is included. Each checked 45, 30, or 15 aims even when Ortho is off. Changing page drops the armed lines. — missing
- Ctrl+Z undoes the last edit. Ctrl+Y redoes it. — missing
- The middle mouse button pans. Movement within 5 view pixels does not pan. The left button does not scroll the sheet. — missing

## Paint

- Stored sections on the open page are painted from the loaded geometry rows. A section on another page is skipped. A section with fewer than two points is not drawn. — PAINT-01
- A section with a color is drawn in that color. A missing color draws no stroke. The line weight is 1, 2, 3, or 4 view pixels, and 2 when it is unset. The weight stays in view pixels as the page zooms. — missing
- A freehand section is the lines between its points. A closed section returns to its first point. A box is the four sides of its two stored corners. An arc edge is the circular sweep through its through-point. If that sweep cannot be drawn, the straight chord is drawn. — missing
- The open draft and the rubber-band are painted while recording, in the fallback orange, at the line weight. An empty draft draws no draft stroke. — PAINT-02
- Vertex marks are painted for every geometry point. Each is a white square, 8 view pixels wide, with a black border. A box draws that square on each of its four corners. A through-point gets the same square and is not a vertex. The squares are not stored and are not hit-tested. — PAINT-03
- Hover on a vertex or through-point fills that square orange. A selected point fills green. Orange wins when both apply. The square does not grow. — missing
- A selected section keeps its color and its body becomes a marching dash. The dash stops when the section is deselected. Hover within 8 view pixels of one edge adds a thin static orange dash on that edge only. A point inside that reach turns orange and the edge is not dashed. — missing
- Dragging a point draws the section at the pointer and leaves the stored section until release. Dragging a selected section draws every selected section shifted by the same amount. — missing
- With Snap on, an orange hollow square sits on the vertex the click would use. A miss or Snap off removes it. The same square can sit on a stored-edge meeting. Two crossing green lines leave it off. — missing
- Guidelines are dashed lines through the armed vertex in both directions, at most two, and they are not stored. A green line is within 5 degrees of a checked angle. A black line is farther. — missing
- Where two green lines cross inside the snap range, a bright red square at the selected-vertex size marks the crossing. A vertex inside that range leaves the red square off. It drops when the grab ends or the lines drop. — missing
- While the linear tool is armed, a measure card follows the pointer. The title is the draft kind, or Arc while a through-point is armed or waiting. It shows the draft point count. Length uses the page scale and the point a click would store, and an arc uses the circular sweep. The card is not stored and is not hit-tested. Esc or Stop hides it. A finish clears the draft numbers and, because the tool stays armed, the card remains. Leaving the sheet hides it. — missing
- Crosshairs follow the pointer while it is over the sheet. They stay in view pixels, so pan and zoom do not move them, and they are not burned into the page. A dialog, a middle-button pan, a focused text box, or leaving the sheet hides them. While the linear tool is armed, they sit on the point a click would store. — missing
- A left drag past 5 view pixels draws the selection window: an orange outline and a faint orange fill. Inside that distance it stays hidden. Release removes it. It is not stored. — missing
- While a geometry paste is armed, the copied sections are drawn faded under the pointer, with a pale box and no border around their points. The ghost is not stored. Esc removes it. — missing
- The Paste and Paste New buttons, when they have a copied shape, draw that shape at about 60 percent opacity plus a box filled at about 8 percent. That box is not stored. — missing
- When the legend is on, a white box with a dark border lists each linear instance on the page: a color swatch, the name, and the length. Dragging it saves the box on the page and does not rewrite the working TIFF. Turning it off removes the box. — missing
- Section strokes, draft marks, the rubber-band, guidelines, snap and crossing marks, hover, the selection window, paste ghosts, the legend, crosshairs, and the measure card are overlays. They are not burned into the working page. — missing

## List

- Page mode is the start. It shows the page list and, under it, the instances that have a section on this page. An instance with no section on this page is left out. An empty page lists nothing. — LIST-01
- Summary mode replaces the page list and shows every instance in the job that has a section. An instance with no sections is not listed. — LIST-02
- Each row is a color swatch, the name, and a length. There are no column headings. A missing color is shown as orange. — missing
- On the page list, the length is the sum of that instance's sections on the open page. On the summary list, the length is the sum of its sections on every page. A stored length of zero on a scaled page is measured and saved before the rows are built. — missing
- A length of zero is shown as 0.0 FT. Any other length is feet to one decimal plus FT, and a length within a twentieth of an inch of a whole inch also shows feet and inches. — missing
- Clicking a page-list row selects every section of that instance on the open page and replaces the previous selection. The page does not change. Recording does not change that selection. — LIST-03
- Clicking a summary-list row selects every section of that instance on the open page. The page does not change. — missing
- The highlighted row is the instance that owns a selected section. Changing pages clears the section selection. — missing
- A double-click on a page-list or summary-list row opens that instance's property sheet. The page does not change. — missing
- The on-page list has no right-click menu. A right-click on a summary row selects that row and offers Properties, plus Go To Page when the instance has sections. Go To Page lists each of those pages once, in page-list order. Choosing one shows that page. — missing
- The page list itself is page titles only, in stored order. Folders are not rows, and that list has no right-click menu. The side column is hidden when the job has no pages. — missing
- Opening a job selects the last page that was viewed, or the first page if that page is gone. — missing
- File, Open Job is a read-only grid of Number, Name, Created, and Store. The filter matches a number or a name, a created-from and created-to day, and a store. Open stays off until a row is selected. — missing

## Paste

- Copy, or Ctrl+C, with one or more sections selected and recording off, opens a choice of same instance or new instance. Cancel writes nothing. Nothing selected, or recording, copies nothing. — missing
- Same-instance paste adds the copied sections under the source instance and does not copy the bag. The name stays. The source sections stay. Every selected section is placed together and keeps its shape, including arcs. — PASTE-01
- New-instance paste creates an instance on the first click, copies the bag once, and names it the first source name plus " copy". A later click in the same paste adds a section of that instance and does not copy the bag again. Starting Copy again starts another instance. — PASTE-02
- The ghost follows the pointer and is not stored. The base starts at the upper left of the copied points. — missing
- A bare Ctrl tap cycles the paste corner on key up: upper left, upper right, lower right, lower left. Nothing is written. A held Ctrl does not cycle. A click during the hold, another modifier, or Z, Y, or Enter already down does not cycle. — PASTE-03
- A click while Ctrl is held writes one paste and leaves the ghost armed. A click without Ctrl writes once and drops the ghost. The new sections become the selection. The corner does not move on the click. — missing
- Ctrl+V writes one paste at the pointer and leaves the ghost armed. It does nothing while recording, while no paste is armed, in a text box, or while renaming pages. — missing
- Esc drops the ghost and writes nothing. Sections already placed stay. Changing pages leaves the paste armed, and the placed copy uses the open page. — missing
- The Paste button and the Paste New button do nothing when nothing has been copied for them. Copy does not fill that older clipboard. — missing
- When that older paste is armed, the status line says to click to place, tap Ctrl to cycle the corner, and press Esc when done. Same-instance placement adds sections to each source and does not copy the bag. New-instance placement creates one instance per source on the first click and later clicks add to those instances. — missing
- Duplicate makes an empty instance with the same name and color, no sections, and a length of zero, and that copy becomes the current instance. The source sections stay. With no current instance, it does nothing. — missing

## Property

- The first finish of an instance copies the tool bag once into the instance bag. A later finish of the same instance does not copy the bag again. The catalog is not written. — PROP-01
- A later change to a tool or template does not push onto instances that already exist. — missing
- The instance sheet is titled Properties and does not change the page. Its columns are Name, Value, Formula, and Result. — missing
- The first row is Length. Its value and formula are blank and cannot be edited. Its result is that instance's stored length, the sum of its sections. — missing
- Each bag row after that shows the shared label, or the key when there is no label. The value is editable. The formula is the shared definition and is display-only. The result is that formula evaluated with this instance's values. — PROP-02
- Name stays first and Color stays second. The other keys follow in alphabetical order. — missing
- In a formula, the length key is the stored length. A formula that needs area or count and does not have it shows a blank result. Any other formula failure shows its message. A blank formula shows a blank result. if() is the conditional. The written form If, then result, evaluates as if() and is not rewritten. — missing
- Save writes the bag values only. It does not write the catalog, does not change the template, and does not change the section's name, color, points, or edges. Cancel closes the sheet. — missing
- The tool sheet shows the measured quantity first, as a read-only row, then each key with an editable value, an editable formula, and a result. Name stays first and Color stays second. — missing
- Adding a property asks for a key, a label, a value type of Number, Text, or Bool, and a unit. The key and the label are required. A key that tool already has is refused. Adding a key does not write other tools or any instance. — missing
- Saving a default tool adds only the keys that custom tools of that same kind do not already have. A key a custom tool already has is left alone. Nothing is deleted. — missing
- Each of linear, area, and count has one default tool. Copy appears only on a default tool. It asks for a name, copies that tool's kind and current values, and the kind cannot be changed. A blank name does nothing. — missing
- Definitions lists each key, a kind of linear, area, count, or all, and an expression. Adding a definition needs a key that already exists. Saving stores the kind and the expression. Shared definitions are not copied into a job. — missing
- Property keys, shared definitions, tool templates, and the project template live in the app-level catalog under the local application data folder, not in the job file. — CAT-01
- File, Job Properties edits the open job's number, name, and description. The name is required. The number must be greater than zero, and the same number cannot be used twice. Changing the number or the name renames the job folder. — JOB-01
- New Job copies the project template bag once, key and value only. An empty template copies nothing. — JOB-02
- Saving the project template stores its values, then adds only missing keys to existing jobs. A key a job already has keeps its value. No key is deleted. — missing

## Page

- Selecting a page loads its sections and shows the 200 DPI TIFF. The decode runs on a background thread to an opaque color bitmap at the full raster size. A cached page is shown from memory. A missing TIFF reports that the TIFF for this page is missing. Opening a page fits the raster in the view. — PAGE-01
- Decoded pages stay in a cache of three full frames. A new page beyond three drops the oldest. A prefetched neighbor is stored only and does not replace the image on screen. — missing
- Zoom and pan are a transform of the pixels already in memory. The wheel does not decode. Each notch multiplies or divides the zoom by 1.1 and keeps it between 0.02 and 12, holding the point under the cursor. When the scaled page is smaller than the view, it is centered. — PAGE-02
- A double-click that no edit handles fits the page in the window. — missing
- Page scale is set on the current page only, and only when one page is selected. Zero or no scale shows "No scale." — SCALE-01
- Architectural, Engineer, and Ratio presets are on the Scale menu, and the preset that matches this page is checked. The stored rate is world feet per paper inch. — missing
- Calibrate is two clicks, then an entered length in feet, inches, and a fraction. The line runs from the first click to the pointer until the second click and is not stored. Ortho on holds the second end on the nearest checked angle. Ortho off leaves the pointer. OK stores entered feet divided by the paper inches of that line. Paper inches are the pixel length divided by the page dots per inch. The caption is the matching preset, or a calibrated caption when none matches. Cancel writes nothing. Two clicks on the same point are refused. — SCALE-02
- The suite says a dimension control stores one dimension mark on the current page. The calibration line is not that mark. — missing
- The page list shows titles. Clicking a title shows that TIFF and keeps the instance the next section will join. — missing
- A page belongs to a folder. Moving a page between folders does not move its TIFF. The page list does not show folders. — missing
- The suite describes Crop as a drag rectangle. Confirm writes a new TIFF page from the full raster. — missing
- Rename Pages walks the page list. A blank title is refused. An unchanged title moves on without saving. While rename is open, the view frames the title-block band at the bottom-right of the page and prefetches the previous and next pages without replacing the image on screen. Escape closes rename. Delete Page is unavailable while rename is open. — missing
- Delete Page asks whether to remove the page, then whether to delete the TIFF. It removes the page, the sections on that page, and an instance whose last section was on that page, with that instance's bag. An instance that still has a section keeps its bag. It also removes that page's overlay marks and the other rows stored on that page. The TIFF is deleted only when the answer is Yes, and only when the file is under the job's pages folder. — missing
- Add Pages imports more PDFs into the open job by file name, or adds a blank page when no PDF is listed. A blank page starts at 36 by 24 inches, as a white 200 DPI sheet, and a name already used gets a numeric suffix. — missing
- Export writes a copy of the selected page. Overlay marks are burned only on that copy. The working TIFF is left as it is. — missing

Linear-path gap rows added. Every existing row was kept. Rows added:

- TOOL-03, TOOL-04
- REC-05, REC-06, REC-07, REC-08, REC-09
- SEL-06, SEL-07, SEL-08, SEL-09, SEL-10, SEL-11, SEL-12
- SNAP-02, SNAP-03
- PAINT-04, PAINT-05
- LIST-04, LIST-05
- PASTE-04, PASTE-05, PASTE-06, PASTE-07, PASTE-08
- PROP-03, PROP-04

Commit 70ce0434b57d867bdaec19875bbf0e0f877933e8 ("Add missing Linear-path rows to outline.csv.") is on origin main. The push succeeded.

Job schema locked in SCHEMA.md. Tables: Job, JobPrice, Page, PageScale, GeometryInstance, GeometrySection, GeometryPoint, GeometryEdgeFlag, and GeometryBag. SUITE_CONTEXT.md says the job schema is SCHEMA.md.

Commit cc7aade0a584043ccc697ec99dbbde3f44d4e9a5 ("Lock job schema in SCHEMA.md.") is on origin main. The push succeeded.

Pointer move stores the rubber-band end:

- src/Workbench.Editor/Record/SheetView.GeometryRecordMove.cs
- GeometryRecordMove, while Linear is armed and the draft has at least one point, stores RubberBandEnd as the GeometryPoint a click at that x, y would add. The band runs from the last draft point to that end.
- With no draft point, or with the tool not armed, the move changes nothing. A no-op leaves a previously stored end in place.
- Draft points are not added or removed. The band is not painted, and no pointer event is hooked.

Deviation: outline REC-02 owns GeometryDraft. RubberBandEnd is a property on SheetView because GeometryDraft.cs is outside the allowed files. AGENTS.md is not in the repo. The end is the raw pointer, the same point GeometryRecordClick stores. Snap, ortho, and guidelines are not applied.

AGENTS.md session rules:

- AGENTS.md
- Standing rules: read SUITE_CONTEXT.md, outline.csv, SCHEMA.md, .ai/STATE.md, and .ai/HANDOFF.md before editing. Do not invent layout. Touch only files the packet lists. One change per packet. New sheet UI goes in its own partial. Do not grow SheetView.xaml.cs, EditorSession.cs, or MainWindow.xaml.cs. Leave unstaged edits alone. Do not copy any file from C:\PlanRabbit or Masonman1/PlanRabbit. Links to old types are forbidden. When finished, update .ai/HANDOFF.md and .ai/STATE.md.

Deviation: none. AGENTS.md was missing at the start of this packet. The suggested rules were written as given.

Commit 772b5148d7d3857d7fe9d803f28f70aa7d311bb9 ("Pointer move stores the rubber-band end.") is on origin main. The push succeeded.

Commit 50d3fc473208e70f742ca71143a19c2b0b259771 ("Add AGENTS.md session rules.") is on origin main. The push succeeded.

Both packets pushed. Files in those commits:

- src/Workbench.Editor/Record/SheetView.GeometryRecordMove.cs
- AGENTS.md
- .ai/HANDOFF.md
- .ai/STATE.md

Deviation: the schema SHA sentence for cc7aade was already an unstaged line in .ai/HANDOFF.md and went out with the pointer-move commit. Scaffold leftovers stayed untracked. One commit per packet. Origin main moved from cc7aade to 50d3fc4.

No-deviation and outline-status rules:

- AGENTS.md
- Build does not deviate. If a packet cannot be completed exactly as written without a file outside the allowed list or without inventing layout, Build stops and writes a report. The report contains only the exact instruction it cannot satisfy, the file or type it needs that is not allowed, and the one-sentence reason that file is required. No suggested fix, no alternative design.
- When a packet completes the concern named in its Goal and lists outline.csv in the allowed files, Build sets that row's Status to Done. If the packet does not allow outline.csv, Build stops and reports under the no-deviation rule.
- The When finished section now records files touched. The old "any deviation" wording is removed.

Deviation: none.

RubberBandEnd moved onto GeometryDraft so REC-02 matches its Owns column. Files touched:

- src/Workbench.Domain/GeometryDraft.cs
- src/Workbench.Editor/Record/SheetView.GeometryRecordMove.cs
- outline.csv
- .ai/HANDOFF.md
- .ai/STATE.md

GeometryDraft.RubberBandEnd is the GeometryPoint a click at that x, y would add. GeometryRecordMove writes Draft.RubberBandEnd while Linear is armed and the draft has at least one point. SheetView no longer has RubberBandEnd. A no-op leaves a previously stored end on the draft. Draft points are not added or removed. The band is not painted. Snap, ortho, and guidelines are not applied.

outline.csv Status is Done for REC-01, REC-02, DATA-01, DATA-02, DATA-03, DATA-04, and PAGE-01. Every other row remains Draft.

Deviation: none.
