# Job schema

The job sqlite holds these tables. The app-level catalog is not in the job sqlite.

## Job

One row. Header values. Numbers are global across stores. The first is 1000. The next is one past the highest positive stored number. A number that is not positive is ignored. Gaps stay unused. A job is one folder with project.sqlite plus plans and pages. stamps and exports are created but not required to open. Open is complete only when project.sqlite, plans, and pages exist. A blank path, a missing folder, and a folder that has only some of those three are refused. The folder leaf is the number, a space, and the sanitized name. FolderPath is the absolute job folder.

- Number INTEGER NOT NULL PRIMARY KEY
- Name TEXT NOT NULL
- Description TEXT NOT NULL
- CreatedUtc TEXT NOT NULL
- FolderPath TEXT NOT NULL

## JobBag

Header values. Key and value. JobFolder.Create creates this table on a new project.sqlite before it returns. A table that already exists is left unchanged. New Job copies ProjectTemplate once into these rows. Save inserts a missing key only. A stored value is not overwritten. No key is deleted. No live push.

- Key TEXT NOT NULL PRIMARY KEY
- Value TEXT NOT NULL

## JobPrice

Unit-price rows. JobFolder.Create creates this table on a new project.sqlite before it returns. A table that already exists is left unchanged. New Job copies them once, key and value only. Save inserts a missing key only. A stored value is not overwritten. No key is deleted. No live push.

- Key TEXT NOT NULL
- Value TEXT NOT NULL
- PRIMARY KEY (Key)

## UiState

One key and one value in the job sqlite. Writing a key replaces its value. Key last-page-id is the page to reopen. Showing a page does not write last-page-id. It is used when no OpenTab rows exist.

- Key TEXT NOT NULL PRIMARY KEY
- Value TEXT NOT NULL

## OpenTab

Open sheet tabs, replaced on tab switch, expand, collapse, and close. Ordinal is the tab order. PageId blank is an empty tab. Active is 1 for the selected tab and 0 for the others. No JSON.

- Ordinal INTEGER PRIMARY KEY
- PageId TEXT NOT NULL
- Active INTEGER NOT NULL

## OpenTabExpand

Expanded page-tree folders for the OpenTab row with the same Ordinal. A tab with no expanded folders has no rows. A PageId or FolderId that no longer exists is skipped when the job opens.

- Ordinal INTEGER NOT NULL
- FolderId TEXT NOT NULL
- PRIMARY KEY (Ordinal, FolderId)

## Page

- Id TEXT NOT NULL PRIMARY KEY
- SortOrder INTEGER NOT NULL
- Title TEXT NOT NULL
- FilePath TEXT NOT NULL
- Dpi INTEGER NOT NULL
- SourcePath TEXT NOT NULL
- SourcePageIndex INTEGER NOT NULL
- PixelWidth INTEGER NOT NULL
- PixelHeight INTEGER NOT NULL
- Photometric TEXT NOT NULL
- Rotation INTEGER NOT NULL
- WidthInches REAL NOT NULL
- HeightInches REAL NOT NULL
- LevelDegrees REAL NOT NULL

Dpi is 200. FilePath is the working TIFF, relative to the job. Each page TIFF has a sibling .raw file (768-byte palette + width × height indices) used for display. The sibling path is the TIFF path plus .raw. It is not a sqlite column. SourcePath is the copied PDF, relative to the job. WidthInches and HeightInches are the pixel size divided by 200. A new page inserts Rotation 0, and the TIFF is upright. A PDF /Rotate is applied to the pixels at ingest and is not written to Page.Rotation. An existing page keeps its stored Rotation, which is still applied as a view transform. Rotation is 0, 90, 180, or 270. A later rotate writes Page.Rotation and does not apply it to the TIFF again. LevelDegrees is in the CREATE. EnsureLevelColumn adds it with ALTER TABLE for a job that does not have the column. LevelDegrees defaults to 0. It is applied as a view transform after Rotation. A later level replaces it. The TIFF file and geometry points are not rewritten. Scale is not written on the page.

Exactly one multi-page PDF whose bookmarks yield at least one sheet is split into one PDF per sheet range under plans/sheets. Several PDFs, a one-page PDF, or a PDF with no usable bookmark keep file-name paging. Bookmarks are read with container nodes kept. A destination page is stored zero-based after subtracting one. No roots counts as no bookmarks. A missing destination, page 0, or a page outside the document is skipped. A container with no page of its own is not a sheet and its children are still walked. The first bookmark on a page, in depth-first order, wins. Kept bookmarks are ordered by page. A sheet runs from its bookmark page through the page before the next kept bookmark, or through the last page. Pages before the first kept bookmark are not copied. Every page rasterized from one sheet PDF uses that bookmark's sanitized title.

## PageGroup

Groups form a ParentId tree. A blank name is refused. A group cannot be its own parent. A parent that is already under the group is refused. ParentId null is a root.

- Id TEXT NOT NULL PRIMARY KEY
- Name TEXT NOT NULL
- ParentId TEXT
- CHECK (length(trim(Name)) > 0)
- CHECK (ParentId IS NULL OR ParentId <> Id)
- FOREIGN KEY (ParentId) REFERENCES PageGroup (Id)

## PageGroupPage

One row places one page in one group. Moving a page writes this row only. Page.FilePath is not written. Deleting a group deletes these rows for that group and sets each child group's ParentId to the deleted group's ParentId. The TIFF under pages/ is not moved or deleted.

- PageId TEXT NOT NULL PRIMARY KEY
- GroupId TEXT NOT NULL
- FOREIGN KEY (PageId) REFERENCES Page (Id)
- FOREIGN KEY (GroupId) REFERENCES PageGroup (Id)

## PageScale

One row for that page. The stored rate is feet per paper inch. Zero is no scale.

- PageId TEXT NOT NULL PRIMARY KEY
- FeetPerPaperInch REAL NOT NULL
- Caption TEXT NOT NULL
- FOREIGN KEY (PageId) REFERENCES Page (Id)

## PageOverlay

One row is one page drawn on a host sheet. The TIFF files are not rewritten. Color is #RRGGBB. The eight point columns are page pixels. Null point columns mean the overlay is placed and not scaled. The first pair is the anchor. For Move, Uniform, and Align, the distance between the sheet points divided by the distance between the overlay points is the uniform scale. Scale is not a column. Mode is Move, Uniform, Align, or Stretch. It is in the CREATE. EnsureModeColumn adds it with ALTER TABLE for a job that does not have the column. Mode defaults to Move. The next Scale starts in the mode that last locked that overlay. Angle is degrees. It is in the CREATE. EnsureAngleColumn adds it with ALTER TABLE for a job that does not have the column. Angle defaults to 0. It is applied when the overlay is drawn. It does not write PageScale and it does not change Page.LevelDegrees. Visible is 1 when the overlay is drawn and 0 when it is hidden. It is in the CREATE. EnsureVisibleColumn adds it with ALTER TABLE for a job that does not have the column. Visible defaults to 1. A hidden overlay is not drawn. Stretch stores the line-match angle in Angle and draws it. That match does not move or scale the overlay. The pin is the first pair. The second pair locks ScaleX and ScaleY and does not change Angle. ScaleX is the sheet X delta divided by the rotated overlay X delta. ScaleY is the sheet Y delta divided by the rotated overlay Y delta. Those scales are not columns. They do not write PageScale and they do not change Page.LevelDegrees.

- Id TEXT NOT NULL PRIMARY KEY
- HostPageId TEXT NOT NULL
- SourcePageId TEXT NOT NULL
- Color TEXT NOT NULL
- OverlayX1 REAL
- OverlayY1 REAL
- SheetX1 REAL
- SheetY1 REAL
- OverlayX2 REAL
- OverlayY2 REAL
- SheetX2 REAL
- SheetY2 REAL
- Mode TEXT NOT NULL DEFAULT 'Move'
- Angle REAL NOT NULL DEFAULT 0
- Visible INTEGER NOT NULL DEFAULT 1
- FOREIGN KEY (HostPageId) REFERENCES Page (Id)
- FOREIGN KEY (SourcePageId) REFERENCES Page (Id)

## GeometryInstance

Type selects the locked DefaultProperty groups copied onto a new instance of a default tool. Those groups are listed under DefaultProperty. A custom tool's new instance copies that tool's ToolBag. That bag was filled from the groups for the tool's Kind. Name and Color are not columns. They are GeometryBag rows.

- Id TEXT NOT NULL PRIMARY KEY
- ToolId TEXT NOT NULL
- Type TEXT NOT NULL

## GeometrySection

PageId is Page.Id. Closed is 1 when the section is closed and 0 when it is open. It is in the CREATE. EnsureClosedColumn adds it with ALTER TABLE for a job that does not have the column. Closed defaults to 0. A box writes 1. A freehand polyline writes 0. An existing section whose last point equals the first is read as closed.

- Id INTEGER PRIMARY KEY
- InstanceId TEXT NOT NULL
- PageId TEXT NOT NULL
- Length REAL NOT NULL
- Closed INTEGER NOT NULL DEFAULT 0
- FOREIGN KEY (InstanceId) REFERENCES GeometryInstance (Id) ON DELETE CASCADE

## GeometryPoint

- SectionId INTEGER NOT NULL
- Ordinal INTEGER NOT NULL
- X REAL NOT NULL
- Y REAL NOT NULL
- PRIMARY KEY (SectionId, Ordinal)
- FOREIGN KEY (SectionId) REFERENCES GeometrySection (Id) ON DELETE CASCADE

## GeometryEdgeFlag

- SectionId INTEGER NOT NULL
- Ordinal INTEGER NOT NULL
- Flag INTEGER NOT NULL
- PRIMARY KEY (SectionId, Ordinal)
- FOREIGN KEY (SectionId) REFERENCES GeometrySection (Id) ON DELETE CASCADE

## GeometryBag

The instance owns the bag. There is no in-memory bag. Name and Color are rows on every instance. A new instance copies the full stored set from its source once. That copy includes Result. It then sets the Name and Color rows. DefaultProperty rows in the groups for GeometryInstance.Type are the source when the tool is the default. ToolBag is the source when the tool is custom. The engine does not read !LinearTotal, !PointCount, or !SegmentCount from DefaultProperty. The Advanced tab and the Form for an existing instance read and write GeometryBag directly. The form reads and writes the Name and Color rows. A color change writes the Color row. A form OK writes the Name and Color rows and does not replace other rows. The three primitives are displayed live from InstancePrimitives.Value and are never stored. The common stored columns are Name/Label, Formula, Input Units, Output Units, Lock, Lightbulb, and AdvancedGroup. Name/Label is Label. Input Units is InputUnits. Output Units is Units. Lock is Locked. Lightbulb is Input. Group is stored only on DefaultProperty. Result is a stored column. Formula text names labels. A user-mode rename of one instance rewrites formula text only in that instance's rows. An existing instance updates only its own rows. It does not re-read the tool. A later change to the tool bag does not change the instance. A Developer change cascades to ToolBags only. Existing instances are not updated and go stale. A Developer cascade and a new ToolBag or GeometryBag instance copy the full stored set from the source. A GeometryBag that has no Label, Formula, InputUnits, Units, Locked, Input, AdvancedGroup, Result, or OrderIndex column is dropped.

- InstanceId TEXT NOT NULL
- Label TEXT NOT NULL
- Formula TEXT NOT NULL
- InputUnits TEXT NOT NULL DEFAULT ''
- Units TEXT NOT NULL
- Locked INTEGER NOT NULL
- Input INTEGER NOT NULL
- AdvancedGroup TEXT NOT NULL DEFAULT ''
- Result TEXT NOT NULL DEFAULT ''
- OrderIndex INTEGER NOT NULL DEFAULT 0
- PRIMARY KEY (InstanceId, Label)
- FOREIGN KEY (InstanceId) REFERENCES GeometryInstance (Id) ON DELETE CASCADE

## GeometryInstancePage

The properties stretch creates, reads, and writes this table. Visible is 1 or 0.

- InstanceId TEXT NOT NULL
- PageId TEXT NOT NULL
- Visible INTEGER NOT NULL
- PRIMARY KEY (InstanceId, PageId)

## Assembly

Future. No code creates, reads, or writes this table. Child of GeometryInstance. The assembly owns AssemblyBag.

- Id TEXT NOT NULL PRIMARY KEY
- InstanceId TEXT NOT NULL
- FOREIGN KEY (InstanceId) REFERENCES GeometryInstance (Id) ON DELETE CASCADE

## AssemblyBag

Future. No code creates, reads, or writes this table. The assembly owns the bag. Copy once at assembly create. No live push.

- AssemblyId TEXT NOT NULL
- PropertyKey TEXT NOT NULL
- Value TEXT NOT NULL
- PRIMARY KEY (AssemblyId, PropertyKey)
- FOREIGN KEY (AssemblyId) REFERENCES Assembly (Id) ON DELETE CASCADE

## Item

Future. No code creates, reads, or writes this table. Child of Assembly. TemplateId points at ItemTemplate in the app catalog.

- Id TEXT NOT NULL PRIMARY KEY
- AssemblyId TEXT NOT NULL
- TemplateId TEXT NOT NULL
- FOREIGN KEY (AssemblyId) REFERENCES Assembly (Id) ON DELETE CASCADE

## ItemBag

Future. No code creates, reads, or writes this table. Live values. A template change overwrites each of these values on every Item with that TemplateId. No key is deleted.

- ItemId TEXT NOT NULL
- PropertyKey TEXT NOT NULL
- Value TEXT NOT NULL
- PRIMARY KEY (ItemId, PropertyKey)
- FOREIGN KEY (ItemId) REFERENCES Item (Id) ON DELETE CASCADE

# App catalog

The app catalog sqlite is catalog.sqlite under %LocalAppData%\PlanRabbit. It is not the job sqlite. Catalog, tool, and instance property methods receive their target as a parameter.

## PropertyKey

- Key TEXT NOT NULL PRIMARY KEY
- Label TEXT NOT NULL
- ValueType TEXT NOT NULL
- Unit TEXT NOT NULL

## Definition

Looked up, not copied.

- Key TEXT NOT NULL
- Kind TEXT NOT NULL
- Expression TEXT NOT NULL
- PRIMARY KEY (Key, Kind)

Kind is linear, area, count, or all.

## PropertyCategory

Global categories for the Advanced property grid. Takeoff Data is inserted when it is missing. That category is locked. It is not renamed or deleted. It is always present.

- Name TEXT NOT NULL PRIMARY KEY
- Locked INTEGER NOT NULL
- SortOrder INTEGER NOT NULL

## PropertyField

One row on the Advanced property grid. Category is a PropertyCategory name. A job-level row may use any category. JobLevel 1 is not deleted. Locked 1 is not renamed or deleted. Linear Total is inserted under Takeoff Data when it is missing. Key is LinearTotal. Name is Linear Total. InputUnit and OutputUnit are empty. Locked is 1. JobLevel is 0. No Definition row is inserted, so the formula is empty. The formula is the Definition expression for that key and Kind all. Result is not stored. A missing result is blank. Linear Total shows 0.

- Key TEXT NOT NULL PRIMARY KEY
- Category TEXT NOT NULL
- Name TEXT NOT NULL
- InputUnit TEXT NOT NULL
- OutputUnit TEXT NOT NULL
- Locked INTEGER NOT NULL
- JobLevel INTEGER NOT NULL

## Preference

A missing key uses the hard-coded default and does not insert a row.

- Key TEXT NOT NULL PRIMARY KEY
- Value TEXT NOT NULL

Snap key is snap-points. Missing or any text other than 0 means on.
Invert key is invert. Missing or any text other than 1 means off.
Last store key is last-store. A missing key means %LocalAppData%\PlanRabbit\Jobs.
Show defaults tab key is show-defaults-tab. The default is 0. Missing or any text other than 1 means off. A missing key does not insert a row.
Custom tool tab key is custom-tool-tab. It stores the last selected Templates sub-tab id for the right-panel list. A missing key does not insert a row.
The Developer tab is always available.

## Store

The store list. The %LocalAppData%\PlanRabbit\Jobs row is inserted when it is missing. IsDefault is 1 only on that row. That row cannot be removed. A cloud-sync path is refused.

- Path TEXT NOT NULL PRIMARY KEY
- IsDefault INTEGER NOT NULL
- SortOrder INTEGER NOT NULL

## ToolTemplate

One default per kind. A custom tool is a named copy. Kind is fixed at copy. Area and count defaults stay later.

- Id TEXT NOT NULL PRIMARY KEY
- Kind TEXT NOT NULL
- Name TEXT NOT NULL
- SourceId TEXT NOT NULL
- IsDefault INTEGER NOT NULL

The linear default is inserted when none exists. Id is linear. Name is Linear. Kind is linear. SourceId is empty. IsDefault is 1.

The name of a default is written only while the Defaults tab is open. IsDefault stays 1. An empty name writes the factory name. Any other caller is refused. Copies and instances are left as they are.

## ToolBag

The tool owns the bag. CopyLinear copies the full stored set from the DefaultProperty rows for the Linear type once for the new tool id. A custom tool of another type copies the full stored set from the groups for that type. Those groups are listed under DefaultProperty. ToolBag is keyed by label. The common stored columns are Name/Label, Formula, Input Units, Output Units, Lock, Lightbulb, and AdvancedGroup. Name/Label is Label. Input Units is InputUnits. Output Units is Units. Lock is Locked. Lightbulb is Input. Group is stored only on DefaultProperty. Result is computed and is not stored. A Developer change cascades to ToolBags only. Existing instances are not updated and go stale. A new instance copies the current bag at create time. A DefaultProperty add inserts the new label into every ToolBag whose tool has IsDefault 0 and whose Kind receives that row's group. A rename, delete, or value change writes that row onto every ToolBag that contains the label. A delete removes that label. A rename writes the new label onto each bag that had the old label and rewrites formula text in every ToolBag. A value change does not add the label to a bag that lacks it. A new instance of a custom tool copies the full stored set once into GeometryBag, except !LinearTotal, !PointCount, and !SegmentCount, which are never stored in GeometryBag. A later change to this bag does not change the instance. A custom tool reads, adds, edits, deletes, and renames inside this bag only. Rename rewrites formulas only in that tool's rows. DefaultProperty is not written. Formula text names labels. A Developer cascade and a new ToolBag or GeometryBag instance copy the full stored set from the source. A tool bag that has no AdvancedGroup or InputUnits column is dropped.

- ToolId TEXT NOT NULL
- Label TEXT NOT NULL
- ValueType TEXT NOT NULL
- Unit TEXT NOT NULL
- Formula TEXT NOT NULL
- Input INTEGER NOT NULL
- InputCondition TEXT NOT NULL
- Units TEXT NOT NULL
- OrderIndex INTEGER NOT NULL
- FormPlacement TEXT NOT NULL
- Locked INTEGER NOT NULL
- AdvancedGroup TEXT NOT NULL DEFAULT ''
- InputUnits TEXT NOT NULL DEFAULT ''
- PRIMARY KEY (ToolId, Label)

## TemplateTab

Templates sub-tabs. Id stays the same for the life of the tab. IsDefaults is 1 on the Defaults tab and 0 on a custom tab. The Defaults name is Defaults. That tab is not renamed or deleted. It is shown only when Preference show-defaults-tab is 1. SortOrder is the tab order.

- Id TEXT NOT NULL PRIMARY KEY
- Name TEXT NOT NULL
- IsDefaults INTEGER NOT NULL
- SortOrder INTEGER NOT NULL
- Exclude INTEGER NOT NULL

Exclude is 1 when the tab is omitted from the custom-tool ComboBox. Any other value means the tab is listed. When the column is missing it is added with default 0, so a tab with no flag stays listed. The Defaults tab is omitted from that ComboBox either way.

The Defaults tab is inserted when no IsDefaults row exists. Id is defaults. Name is Defaults. IsDefaults is 1. SortOrder is 0. Exclude is 0.

## TemplateTabItem

One tool or one folder under a TemplateTab. A tool row sets ToolId and leaves FolderId empty. A folder row sets FolderId and leaves ToolId empty. Name is the folder title and is empty on a tool row. The tool title is ToolTemplate.Name. ParentId empty is a root. A child sets ParentId to its parent FolderId. SortOrder is the order among siblings.

- TabId TEXT NOT NULL
- ToolId TEXT NOT NULL
- FolderId TEXT NOT NULL
- Name TEXT NOT NULL
- ParentId TEXT NOT NULL
- SortOrder INTEGER NOT NULL
- PRIMARY KEY (TabId, ToolId, FolderId)

The factory Linear tool is placed on the Defaults tab when that ToolId is missing there. ToolId is linear. No second default tool is inserted.

## ProjectTemplate

Header values. New Job copies them once into the job. Save pushes missing keys only. Existing job values are not overwritten. No key is deleted. No live push. An empty template is allowed.

- Key TEXT NOT NULL PRIMARY KEY
- Value TEXT NOT NULL

## ProjectTemplatePrice

Unit prices. New Job copies them once into JobPrice. Save pushes missing keys only. Existing job values are not overwritten. No key is deleted. No live push.

- Key TEXT NOT NULL PRIMARY KEY
- Value TEXT NOT NULL

## ItemTemplate

A change pushes to every live Item with that TemplateId.

- Id TEXT NOT NULL PRIMARY KEY

## ItemTemplateBag

The change writes each of these values onto every live Item with that TemplateId. An existing live value is overwritten. No key is deleted.

- TemplateId TEXT NOT NULL
- PropertyKey TEXT NOT NULL
- Value TEXT NOT NULL
- PRIMARY KEY (TemplateId, PropertyKey)

The push reads Item.Id and Item.TemplateId. It writes ItemBag.ItemId, ItemBag.PropertyKey, and ItemBag.Value.

## DefaultProperty

The default property set. Group and Label are the key. AdvancedGroup is the Advanced grid group. A seeded _Item row stores Item. A seeded _Takeoff Item, _Line, _Linear, _Area, or _Count row stores Takeoff Data. A seeded _Assembly or _Part row stores Estimating. A seeded _Job row stores Job. A table without Group, AdvancedGroup, or InputUnits is dropped. The common stored columns are Name/Label, Formula, Input Units, Output Units, Lock, Lightbulb, and AdvancedGroup. Name/Label is Label. Input Units is InputUnits. Output Units is Units. Lock is Locked. Lightbulb is Input. Group is stored only on DefaultProperty. Result is computed and is not stored.

When the table has no rows, and when import runs, every row is replaced from artifacts/default-properties.csv. The same label may appear in more than one group. The system primitives !LinearTotal, !PointCount, and !SegmentCount are in group _Takeoff Item. Their ValueType is Number. Input is 0. Locked is 1. Formula and Units are empty. AdvancedGroup is Takeoff Data. The takeoff engine hardcodes those three labels and does not read them from DefaultProperty. The three system primitives appear in the Developer grid as read-only synthetic rows so they can be referenced in formulas; they are never stored in DefaultProperty and are hardcoded by the engine. Other seeded ValueTypes are Number for Qty, Cost, Markup, Price, Area, Length, and Count fields, and Text otherwise. Formula, Unit, Units, InputUnits, InputCondition, and FormPlacement are empty on a seeded row. Formula text names labels. Type selects which groups a new instance or a new custom tool copies. Linear receives _Item, _Takeoff Item, _Line, and _Linear. Area receives _Item, _Takeoff Item, and _Area. Count receives _Item, _Takeoff Item, and _Count. Segment receives _Item, _Takeoff Item, _Line, and _Segment. Assembly receives _Item and _Assembly. Part receives _Item and _Part. Job receives _Job. Item receives _Item. A type outside that map receives no rows. A new instance of the default tool copies the full stored set from the rows in its Type's groups once into GeometryBag. A Developer cascade and a new ToolBag or GeometryBag instance copy the full stored set from the source. The three system primitives are written by the engine, not from those DefaultProperty rows. The Developer tab is always available. It shows the rows grouped by Group. Add, delete, rename, and lock save to DefaultProperty. Add stores the selected row's group. When no row is selected, or that group is empty, Add stores `_Item`. A Developer change cascades to ToolBags only. Existing instances are not updated and go stale. A new instance copies the current bag at create time. That add inserts the new label into every ToolBag whose tool has IsDefault 0 and whose Kind receives the group. The row is still there after the catalog is opened again. Import replaces every row from artifacts/default-properties.csv and keeps each row's group. A rename, delete, or value change is written to every ToolBag that contains the label. A rename writes the new label onto each ToolBag that had the old label and rewrites formula text in DefaultProperty and every ToolBag. A delete removes that label from every ToolBag. A value change copies the full stored set onto each ToolBag that has the label. The Developer grid Group cell is a dropdown of the known groups; free-text group names are not allowed.

- Group TEXT NOT NULL
- Label TEXT NOT NULL
- ValueType TEXT NOT NULL
- Unit TEXT NOT NULL
- Formula TEXT NOT NULL
- Input INTEGER NOT NULL
- InputCondition TEXT NOT NULL
- Units TEXT NOT NULL
- OrderIndex INTEGER NOT NULL
- FormPlacement TEXT NOT NULL
- Locked INTEGER NOT NULL
- AdvancedGroup TEXT NOT NULL DEFAULT ''
- InputUnits TEXT NOT NULL DEFAULT ''
- PRIMARY KEY (Group, Label)
