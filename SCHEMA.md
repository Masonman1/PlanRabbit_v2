# Job schema

The job sqlite holds these tables. The app-level catalog is not in the job sqlite.

## Job

One row. Header values. Numbers are global across stores. The first is 1000. The next is one past the highest positive stored number. A number that is not positive is ignored. Gaps stay unused. A job is one folder with project.sqlite plus plans and pages. stamps and exports are created but not required to open. Open is complete only when project.sqlite, plans, and pages exist. A blank path, a missing folder, and a folder that has only some of those three are refused. The folder leaf is the number, a space, and the sanitized name. FolderPath is the absolute job folder. JobFolder.WriteJob inserts a Job row even when the Job table already exists. Called on an existing folder, that insert can add a second Job row when Number is not already the primary key.

- Number INTEGER NOT NULL PRIMARY KEY
- Name TEXT NOT NULL
- Description TEXT NOT NULL
- CreatedUtc TEXT NOT NULL
- FolderPath TEXT NOT NULL

## JobBag

Header values. Key and value. JobFolder.Create creates this table on a new project.sqlite before it returns. A table that already exists is left unchanged. New Job copies ProjectTemplate once into these rows. Save inserts a missing key only. A stored value is not overwritten. No key is deleted. No live push. Rows are written and never read.

- Key TEXT NOT NULL PRIMARY KEY
- Value TEXT NOT NULL

## JobPrice

Unit-price rows. JobFolder.Create creates this table on a new project.sqlite before it returns. A table that already exists is left unchanged. New Job copies them once, key and value only. Save inserts a missing key only. A stored value is not overwritten. No key is deleted. No live push. Rows are written and never read.

- Key TEXT NOT NULL
- Value TEXT NOT NULL
- PRIMARY KEY (Key)

## UiState

One key and one value in the job sqlite. Writing a key replaces its value. Key last-page-id is the page to reopen. It is written when open tabs are saved: a tab is added outside restore, the selected tab changes, a tab closes, the shown page is cleared, the window closes, or a page-tree folder expands or collapses. Showing a page on a tab that already exists does not write it. JobSession.Show reads it when the job has pages. LastPage.ShownPage returns the page id it is given. The one-argument form throws when that id is null and does not read the stored id. The folder form reads last-page-id when the page id argument is null and the job has pages. That id is the page opened only when no OpenTab rows exist.

- Key TEXT NOT NULL PRIMARY KEY
- Value TEXT NOT NULL

## OpenTab

Open sheet tabs, replaced on tab switch, expand, collapse, and close. Ordinal is the tab order. PageId blank is an empty tab. Active is 1 for the selected tab and 0 for the others. No JSON. Deleting a page deletes the rows for that page and the OpenTabExpand rows for those ordinals. Foreign keys are off on that delete, so the rows are removed in the same transaction.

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
- LevelDegrees REAL NOT NULL DEFAULT 0

Dpi is 200. FilePath is the working TIFF, relative to the job. Each page TIFF has a sibling .raw file (768-byte palette + width × height indices) used for display. The sibling path is the TIFF path plus .raw. It is not a sqlite column. SourcePath is the absolute path of the PDF selected in the dialog. The source PDF is not copied into the job. WidthInches and HeightInches are the pixel size divided by 200. Dpi, SourcePath, SourcePageIndex, Photometric, WidthInches, and HeightInches are intentionally unused. Insert writes them. No query reads them. A new page inserts Rotation 0, and the TIFF is upright. A PDF /Rotate is applied to the pixels at ingest and is not written to Page.Rotation. An existing page keeps its stored Rotation, which is still applied as a view transform. Rotation is 0, 90, 180, or 270. A later rotate writes Page.Rotation and does not apply it to the TIFF again. LevelDegrees is created with DEFAULT 0. A missing LevelDegrees column fails. It is applied as a view transform after Rotation. A later level replaces it. The TIFF file and geometry points are not rewritten. Scale is not written on the page.

The parent does not open the PDF. Raster processes start immediately and read the absolute path selected in the dialog. Exactly one multi-page PDF whose bookmarks yield at least one sheet is rasterized from that PDF by sheet range. No sheet PDF is written under plans/sheets. Several PDFs, a one-page PDF, or a PDF with no usable bookmark keep file-name paging. Bookmarks are read with container nodes kept. A destination page is stored zero-based after subtracting one. No roots counts as no bookmarks. A missing destination, page 0, or a page outside the document is skipped. A container with no page of its own is not a sheet and its children are still walked. The first bookmark on a page, in depth-first order, wins. Kept bookmarks are ordered by page. A sheet runs from its bookmark page through the page before the next kept bookmark, or through the last page. Pages before the first kept bookmark are not rasterized. Every page rasterized from one sheet range uses that bookmark's sanitized title.

## PageGroup

Groups form a ParentId tree. A blank name is refused. A group cannot be its own parent. A parent that is already under the group is refused. ParentId null is a root.

- Id TEXT NOT NULL PRIMARY KEY
- Name TEXT NOT NULL
- ParentId TEXT
- CHECK (length(trim(Name)) > 0)
- CHECK (ParentId IS NULL OR ParentId <> Id)
- FOREIGN KEY (ParentId) REFERENCES PageGroup (Id)

## PageGroupPage

One row places one page in one group. Moving a page writes this row only. Page.FilePath is not written. Deleting a group deletes these rows for that group and sets each child group's ParentId to the deleted group's ParentId. Deleting a page deletes this row. The TIFF under pages/ is not moved or deleted.

- PageId TEXT NOT NULL PRIMARY KEY
- GroupId TEXT NOT NULL
- FOREIGN KEY (PageId) REFERENCES Page (Id)
- FOREIGN KEY (GroupId) REFERENCES PageGroup (Id)

## PageScale

One row for that page. The stored rate is feet per paper inch. Zero is no scale. Deleting the page deletes this row.

- PageId TEXT NOT NULL PRIMARY KEY
- FeetPerPaperInch REAL NOT NULL
- Caption TEXT NOT NULL
- FOREIGN KEY (PageId) REFERENCES Page (Id)

## PageOverlay

One row is one page drawn on a host sheet. The TIFF files are not rewritten. Color is #RRGGBB. The eight point columns are page pixels. Null point columns mean the overlay is placed and not scaled. The first pair is the anchor. For Move, Uniform, and Align, the distance between the sheet points divided by the distance between the overlay points is the uniform scale. Scale is not a column. Mode is Move, Uniform, Align, or Stretch. It is in the CREATE and defaults to Move. A missing Mode column fails. The next Scale starts in the mode that last locked that overlay. Angle is degrees. It is in the CREATE and defaults to 0. A missing Angle column fails. It is applied when the overlay is drawn. It does not write PageScale and it does not change Page.LevelDegrees. Visible is 1 when the overlay is drawn and 0 when it is hidden. It is in the CREATE and defaults to 1. A missing Visible column fails. Deleting the host page or the source page deletes this row. A hidden overlay is not drawn. Stretch stores the line-match angle in Angle and draws it. That match does not move or scale the overlay. The pin is the first pair. The second pair locks ScaleX and ScaleY and does not change Angle. ScaleX is the sheet X delta divided by the rotated overlay X delta. ScaleY is the sheet Y delta divided by the rotated overlay Y delta. Those scales are not columns. They do not write PageScale and they do not change Page.LevelDegrees.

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

GeometryInstance, GeometryBag, GeometrySection, GeometryPoint, and GeometryEdgeFlag are created only on the first geometry write. The Properties dialog is the editor for one explicit target. One method opens it. That method classifies the target, loads its bag, holds the draft, and routes Save. Callers pass only that target: a new instance from an item id and a job folder, an existing instance id and a job folder, or an item id. The opener classifies an item with the custom-tool check. It does not add a second classifier. An instance target includes the job folder, because that instance lives in that job sqlite. Callers do not build a GeometryInstance, do not choose a form kind, do not read a bag, and do not look up window state to find the target. A default or custom item id is an item. Form Builder is a view in that dialog only for an item. An instance dialog does not open Form Builder. Unsaved edits live only inside that open dialog. Nothing else reads them. After the dialog closes, sqlite is what every read uses. An instance form projects the item's OnForm, form order, size, and position, and the item canvas. It does not invent rows for the three primitives and does not write them. A new-instance dialog seeds its draft by reading the source rows and does not write. The opener reads the item kind and classifies the source. A default item's source is the DefaultProperty groups for that type. A custom item's source is that item's ToolBag. The three system primitives are skipped. The Name row stays the Formula stored on that source. The dialog does not write a name column. The item name is the Result of the formula on the bag row whose Name is Name. The bag stores that formula. Cancel discards the draft and writes nothing. Save inserts GeometryInstance and GeometryBag in one transaction from the draft, then sets Name and Color from the draft. ToolId is the item id. Type is that item's kind. The existing Sheet.Arm call then runs with the new instance id. Name and Color are not columns. They are GeometryBag rows. Name is that bag's Name row. There is no docked properties inspector and no Advanced ribbon tab.

- Id TEXT NOT NULL PRIMARY KEY
- ToolId TEXT NOT NULL
- Type TEXT NOT NULL

## GeometrySection

PageId is Page.Id. Closed is 1 when the section is closed and 0 when it is open. It is in the CREATE and defaults to 0. A missing Closed column fails. A box writes 1. A circle writes 1. A freehand polyline writes 0. Read uses the stored flag. A section whose last point equals the first stays open when the stored flag is 0. PageId references Page. There is no ON DELETE action. Page delete stays the explicit path with foreign keys off. A missing foreign key fails, the same way a missing column fails.

- Id INTEGER PRIMARY KEY
- InstanceId TEXT NOT NULL
- PageId TEXT NOT NULL
- Length REAL NOT NULL
- Closed INTEGER NOT NULL DEFAULT 0
- FOREIGN KEY (InstanceId) REFERENCES GeometryInstance (Id) ON DELETE CASCADE
- FOREIGN KEY (PageId) REFERENCES Page (Id)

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

The instance owns the bag. Unsaved edits live only inside the open Properties dialog. Nothing else reads them. After the dialog closes, sqlite is what every read uses. Name and Color are rows on every instance. A new instance copies the stored rows from its source once, including OrderIndex, DecimalPlaces, and Type. The copy leaves the Result column empty. DecimalPlaces is not written again. An instance cannot edit it. Type is copied once and is not written again. An instance cannot edit Type. Advanced and Developer edit it on the definition. The bag stores the formula. The value is the Result. The computed Result is not stored. The dialog shows the Result and does not write it. Save then sets the Name and Color rows from the draft. UpsertBagRow leaves OrderIndex at 0 on a new Name or Color row and does not change Type when the row is already stored. A new Name row stores Type Text. A new Color row stores Type Number. DefaultProperty rows in the groups for GeometryInstance.Type are the source when the tool is the default. ToolBag is the source when the tool is custom. The copy skips a name the one evaluator names exactly. A name that only starts with ! is not skipped and is not a primitive. GeometryBag stores Type. It does not store Hidden, OnForm, or the form layout columns. An instance save does not write them. An instance Advanced grid does not add, edit, or delete a row. An existing-instance dialog loads that instance by id from the job folder on the target and reads that instance's GeometryBag. Save writes Name, Formula, InputUnits, Units, Locked, Input, AdvancedGroup, and OrderIndex for that instance through PropertyStore.WriteInstance, one existing row per call, and closes. It does not write DecimalPlaces or Type. Cancel writes nothing. It does not arm the sheet. One primitive evaluator takes an explicit target. Empty, catalog, item, and a new instance yield 0. An existing instance uses that instance's geometry only. The stored skip is the three exact names !LinearTotal, !PointCount, and !SegmentCount. A name that only starts with ! is not skipped and is not a primitive. They are never stored. No method finds the instance by scanning windows. The Takeoff field on an existing instance is that instance's length from the one evaluator. A new instance and an item show 0. Takeoff is not written. The common stored columns are Name, Formula, Input Units, Output Units, Lock, Lightbulb, and AdvancedGroup. Input Units is InputUnits. Output Units is Units. Lock is Locked. Lightbulb is Input. Changing Input Units stores that same text in Units. Output Units can later store a different text. That write does not convert. A Number Result is the formula value converted from Input Units to Output Units. The shown Result uses DecimalPlaces digits after the point. Round(value) uses 0 digits. Round(value, places) uses that digit count when places is 0 through 15. The outermost Round overrides DecimalPlaces. A Round whose place count is outside that range is not a number. DecimalPlaces does not change the number a lookup reads. A Text Result is the join and is not converted. The same unit text on both sides leaves the number unchanged. An empty Input Units or Output Units reads as the Formula of the row named Scale Units in that bag. That read does not convert. An empty Scale Units Formula leaves the number unchanged. $ on either side leaves the number unchanged. Scale Units on either side leaves the number unchanged unless the target is an existing instance, the job folder is non-empty, every section has a non-empty PageId, and every distinct page has a positive finite page scale. Zero sections, a catalog target, an item, or a new instance is not a usable scale. A usable scale converts Scale Units as FT. The feet-per-paper-inch rate is not applied. Otherwise only IN, FT, YD, MI, MM, CM, M, and KM convert. Any other text leaves the number unchanged. Type picks the reading. Text, CheckBox, Color, and Memo join [Name] and the characters typed outside brackets. Number math uses numbers, +, -, *, /, parentheses, and [Name]. [Name] is the only lookup. A Number lookup uses the referenced number before conversion. A Text lookup uses the referenced Result. The conversion is not stored. Lightbulb is the visibility flag. Hiding or showing rows by that flag does not write Input. Group is stored only on DefaultProperty. Formula text names properties by Name. Load reads OrderIndex and sorts by OrderIndex, then Name. The Properties dialog and the Developer grid store OrderIndex as the row's index in the full list. Both skip a system primitive. Developer also skips a row with an empty name or group. A skipped row keeps its previous OrderIndex. An existing instance updates only its own rows. It does not re-read the tool. A later change to the tool bag does not change the instance. The Developer tab writes DefaultProperty only and passes the empty/catalog target. Existing ToolBags are not updated. Existing instances are not updated and go stale. A new instance copies the current bag at create time. A missing Type column is added. Existing rows receive Number. On that add, a row whose Name is Name is set to Text. A later open does not change a stored Type. A missing DecimalPlaces column is added. Existing rows receive 0. Any other missing column fails. There is no docked properties inspector and no Advanced ribbon tab.

- InstanceId TEXT NOT NULL
- Name TEXT NOT NULL
- Formula TEXT NOT NULL
- InputUnits TEXT NOT NULL DEFAULT ''
- Units TEXT NOT NULL
- Locked INTEGER NOT NULL
- Input INTEGER NOT NULL
- AdvancedGroup TEXT NOT NULL DEFAULT ''
- Result TEXT NOT NULL DEFAULT ''
- OrderIndex INTEGER NOT NULL DEFAULT 0
- DecimalPlaces INTEGER NOT NULL DEFAULT 0
- Type TEXT NOT NULL DEFAULT 'Number'
- PRIMARY KEY (InstanceId, Name)
- FOREIGN KEY (InstanceId) REFERENCES GeometryInstance (Id) ON DELETE CASCADE

## GeometryInstancePage

A visibility write or a new instance creates this table when it is missing. ReadPageVisible reads it. Visible is 1 or 0. Deleting a page deletes rows for that page. Deleting an instance with no sections left deletes its GeometryInstancePage rows in that same delete. A job with no GeometryInstancePage table has no rows to delete. InstanceId references GeometryInstance. PageId references Page. There is no ON DELETE action. A missing foreign key fails, the same way a missing column fails.

- InstanceId TEXT NOT NULL
- PageId TEXT NOT NULL
- Visible INTEGER NOT NULL
- PRIMARY KEY (InstanceId, PageId)
- FOREIGN KEY (InstanceId) REFERENCES GeometryInstance (Id)
- FOREIGN KEY (PageId) REFERENCES Page (Id)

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

The app catalog sqlite is catalog.sqlite under %LocalAppData%\PlanRabbit. It is not the job sqlite. Catalog, tool, and instance property methods receive their target as a parameter. PropertyKey, Definition, Preference, Store, ToolTemplate, ProjectTemplate, and ProjectTemplatePrice have no CREATE in code. Open checks their columns. When ToolTemplate exists and FormGridWidth or FormGridHeight is missing, Open adds that column. Existing rows receive empty text. Any other missing column on those tables fails. ToolTemplate does not require Name or SourceId. The app does not read them and does not write them. No ALTER drops them. A table that still has them is an old catalog and is not converted.

PropertyStore is the only place that decides bag or table. Definition is DefaultProperty and PropertyKey. Template is ToolBag. Instance is GeometryBag. Callers pass a target and a key. The form reads with Read and shows Compute. Compute evaluates from the draft and the geometry target and does not choose a bag. An existing-instance form writes through WriteInstance, which updates an existing GeometryBag row and does not insert one. The Advanced grid reads with Read. It passes a target and a key and does not name a table or choose a bag. An existing-instance Advanced accept writes through WriteInstance and does not insert. Advanced does not call WriteTemplate or WriteDefinition. The Input grid reads with Read. It passes a target and a key and does not name a table or choose a bag. An existing-instance Input accept writes through WriteInstance and does not insert. Input does not call WriteTemplate or WriteDefinition. New-instance insert and template SaveTool stay on the existing writers. The Developer tab reads with Read. It passes a definition target and a key and does not name a table or choose a bag. DefinitionKeys supplies those pairs. A definition write goes through WriteDefinition. Delete, and the old row after a rename or group move, goes through DeleteDefinition. WriteDefinition does not write ToolBag or GeometryBag. DeleteDefinition does not write ToolBag or GeometryBag. Push is the only copy of a definition key or group onto a ToolBag. An empty key copies every row in that definition group. A key copies that one Name. MatchingTemplates returns the custom tools whose type groups include that definition group. Developer calls MatchingTemplates and then Push for each of those tools. Push writes that one ToolBag. GeometryBag is not written. Existing instances stay stale. The Form Builder reads with Read. It passes a target and a key and does not name a table or choose a bag. A template layout write goes through WriteTemplate. A definition layout write goes through WriteDefinition. Those writes run when the dialog Saves. Cancel writes nothing. The form grid stays on SaveTool. A definition layout write does not update ToolBag or GeometryBag. A template layout write does not update other tools or instances. New-instance insert and SaveTool stay on the existing writers. The lists do not call PropertyStore. PropertyStore is the sole owner for the moved definition, template, and existing-instance paths. WriteDefaultProperty, SaveInstanceRows, WriteToolBag, WriteToolOrder, WriteDefaultOrder, InsertDefaultProperty, DeleteDefaultProperty, UpdateToolBagFormula, ReadDefaultProperty, ReadDefaultProperties, and ReadToolBagRow are gone. New-instance insert, SaveTool, and copy at create stay on the existing writers. The unused Definition table stays unused.

## PropertyKey

No code creates this table. Open checks the columns. PropertyStore updates the row for Key when it exists and inserts it when it does not.

- Key TEXT NOT NULL PRIMARY KEY
- Label TEXT NOT NULL
- ValueType TEXT NOT NULL
- Unit TEXT NOT NULL

## Definition

Unused. No caller reads or writes a row. Open requires the table. No code creates this table.

- Key TEXT NOT NULL
- Kind TEXT NOT NULL
- Expression TEXT NOT NULL
- PRIMARY KEY (Key, Kind)

Kind is linear, area, count, or all.

## PropertyCategory

Unused. No caller creates, reads, or writes this table. Open does not require it.

- Name TEXT NOT NULL PRIMARY KEY
- Locked INTEGER NOT NULL
- SortOrder INTEGER NOT NULL

## PropertyField

Unused. No caller creates, reads, or writes this table. Open does not require it.

- Key TEXT NOT NULL PRIMARY KEY
- Category TEXT NOT NULL
- Name TEXT NOT NULL
- InputUnit TEXT NOT NULL
- OutputUnit TEXT NOT NULL
- Locked INTEGER NOT NULL
- JobLevel INTEGER NOT NULL

## Preference

No code creates this table. Open checks the columns. Read returns no row when the key is absent. It does not insert a row. Write inserts a row when the key is absent and replaces the value when the key is present.

- Key TEXT NOT NULL PRIMARY KEY
- Value TEXT NOT NULL

Snap key is snap-points. A missing key returns off and does not insert a row. Any stored text other than 0 means on.
Invert key is invert. A missing key returns off and does not insert a row. Stored text 1 means on. Any other stored text means off.
Last store key is last-store. A missing key does not insert a row and does not select a store. An empty stored value means the canonical %LocalAppData%\PlanRabbit\Jobs path. Dialogs use it only to pre-select a combobox. A missing key or a missing folder does not stop the dialog from opening.
Show defaults tab key is show-defaults-tab. A missing key returns off and does not insert a row. Any stored text other than 1 means off.
Custom tool tab key is custom-tool-tab. It stores the last selected Templates sub-tab id for the right-panel list. A missing key returns empty and does not insert a row.
Line width key is line-width. A missing key returns 1 and does not insert a row. A stored value that is not a finite number returns 1. A value below 0.5 is read as 0.5.
Last job key is last-job. It stores the absolute job folder. A missing key reads as blank and does not insert a row. A blank value and a folder that is not a complete job are ignored on reopen. Open, New Job, Move, and saving job properties write the folder. Deleting or restoring the open job writes an empty value when the stored folder is that job.
Form layout key form-layout, form label gap key form-label-gap, form leading gap key form-leading-gap, form grid key form-grid, and form field position key form-field-xy are not read and are not written. The item bag and the template grid size are the form. An instance dialog reads that stored item form and does not write it.
Property grid column keys start with property-grid-columns. A grid with no name uses property-grid-columns. A named grid uses property-grid-columns- and the grid name. The Developer grid key is property-grid-columns-DeveloperGrid. The Advanced grid key is property-grid-columns-AdvancedGrid. A missing key does not insert a row. Each line is the column mapping name, the width, and 1 when the column is hidden or 0 when it is shown, separated by |. An empty width leaves the width unchanged. A line that does not parse is skipped.
The Developer tab is always available.

## Store

The store list. No code creates this table. Open checks the columns. A missing %LocalAppData%\PlanRabbit\Jobs row throws "Store is missing." It is not inserted. IsDefault is 1 only on that row. Open does not create its folder. That row cannot be removed or relocated. Recreate creates only that canonical folder and copies no jobs. A job written under that row creates the folder as part of the write. Any other row whose folder is not on disk stays in the list. Open does not create it. A job write does not create it. Relocate updates Path, keeps IsDefault and SortOrder, creates only the new folder, and copies no jobs. A cloud-sync path is refused. Remove deletes that row only while its folder is still absent. Listing jobs and the next job number skip a store folder that is not on disk. When relocate or remove replaces the path stored in last-store, that action writes last-store. Relocate writes the new path. Remove writes the default store path.

- Path TEXT NOT NULL PRIMARY KEY
- IsDefault INTEGER NOT NULL
- SortOrder INTEGER NOT NULL

## ToolTemplate

One default per kind. A custom tool is a copy. Kind is fixed at copy. Area and count defaults stay later. No code creates this table. Open checks the columns. Name is not the item name. SourceId is not read and not written.

- Id TEXT NOT NULL PRIMARY KEY
- Kind TEXT NOT NULL
- IsDefault INTEGER NOT NULL
- FormGridWidth TEXT NOT NULL DEFAULT ''
- FormGridHeight TEXT NOT NULL DEFAULT ''

FormGridWidth and FormGridHeight are the form grid. Empty text means 440 by 320. There is one canvas per item. The bag is per Name, so the canvas is not a bag row. Instances do not copy it. Open adds a missing column. Existing rows receive empty text. Any other missing column fails.

The linear default is inserted when none exists. Id is linear. Kind is linear. IsDefault is 1. The insert leaves the grid columns at the default empty text. It does not write a name column.

The Properties dialog Save writes that tool's rows and the two grid columns in one transaction. It does not write a name column. IsDefault stays 1. Copies and instances are left as they are. The item name is the Result of the formula on the bag row whose Name is Name. The bag stores that formula. A custom item reads that formula from ToolBag. A default item reads that formula from DefaultProperty, the first Name row in that type's read order. The copy sets IsDefault to 0, copies the bag, and writes the entered name onto the new ToolBag Name formula. An empty entered value leaves the copied formula. It does not substitute Linear. The Templates list and the form show the Name Result. Lists (Templates, page tree, summary, legend) and the form show the Name Result. Advanced Formula and the Developer Formula column show the stored formula. A blank formula stays a blank Result.

## ToolBag

The tool owns the bag. CopyLinear copies the full stored set from the DefaultProperty rows for the Linear type once for the new tool id. A custom tool of another type copies the full stored set from the groups for that type. Those groups are listed under DefaultProperty. ToolBag is keyed by Name. The common stored columns are Name, Formula, Input Units, Output Units, Lock, Lightbulb, and AdvancedGroup. Input Units is InputUnits. Output Units is Units. Lock is Locked. Lightbulb is Input. Changing Input Units stores that same text in Units. Output Units can later store a different text. That write does not convert. A Number Result is the formula value converted from Input Units to Output Units. The shown Result uses DecimalPlaces digits after the point. Round(value) uses 0 digits. Round(value, places) uses that digit count when places is 0 through 15. The outermost Round overrides DecimalPlaces. A Round whose place count is outside that range is not a number. DecimalPlaces does not change the number a lookup reads. A Text Result is the join and is not converted. The same unit text on both sides leaves the number unchanged. An empty Input Units or Output Units reads as the Formula of the row named Scale Units in that bag. That read does not convert. An empty Scale Units Formula leaves the number unchanged. $ on either side leaves the number unchanged. Scale Units on either side leaves the number unchanged unless the target is an existing instance, the job folder is non-empty, every section has a non-empty PageId, and every distinct page has a positive finite page scale. Zero sections, a catalog target, an item, or a new instance is not a usable scale. A usable scale converts Scale Units as FT. The feet-per-paper-inch rate is not applied. Otherwise only IN, FT, YD, MI, MM, CM, M, and KM convert. Any other text leaves the number unchanged. Type picks the reading. Text, CheckBox, Color, and Memo join [Name] and the characters typed outside brackets. Number math uses numbers, +, -, *, /, parentheses, and [Name]. [Name] is the only lookup. A Number lookup uses the referenced number before conversion. A Text lookup uses the referenced Result. The conversion is not stored. Lightbulb is the visibility flag. Hiding or showing rows by that flag does not write Input. Group is stored only on DefaultProperty. Result is computed and is not stored. One primitive evaluator takes an explicit target. Empty, catalog, item, and a new instance yield 0. An existing instance uses that instance's geometry only. The stored skip is the three exact names !LinearTotal, !PointCount, and !SegmentCount. A name that only starts with ! is not skipped and is not a primitive. They are never stored. No method finds the instance by scanning windows. A tool dialog reads that tool's bag. DefaultProperty groups are the bag for the default tool. ToolBag is the bag for a custom tool. Save writes that bag and ToolTemplate.FormGridWidth and ToolTemplate.FormGridHeight in one transaction and closes. It does not write ToolTemplate.Name. The Result of the formula on the row whose Name is Name is the custom item name. The bag stores that formula. Cancel writes nothing. It does not arm the sheet. A custom-tool Save does not write DefaultProperty. The Developer tab reads with Read and writes through WriteDefinition. It passes a definition target and a key and does not name a table or choose a bag. A definition write does not update existing ToolBags. An explicit Push copies one definition key, or every row in the group when the key is empty, onto one custom ToolBag. Developer calls MatchingTemplates and then Push for each custom tool whose type groups include that group. Existing instances are not updated and go stale. Copy at create stays. A new instance copies the current bag at create time. A new instance of a custom tool copies that bag once into GeometryBag, including OrderIndex, except a name the one evaluator names exactly, which is never stored in GeometryBag. A name that only starts with ! is not a primitive and is not skipped. OnForm and the form layout columns are not copied into GeometryBag. A later change to this bag does not change the instance. A custom-tool Advanced draft may add or delete a name. Properties Save writes that through SaveTool only. Instances stay as they are. Formula text names properties by Name. A tool bag that has no AdvancedGroup or InputUnits column fails. The table is not dropped. Unit, InputCondition, and FormPlacement are intentionally unused. A copy writes those three empty from DefaultProperty. No screen reads or edits them. OnForm, FormOrder, FormWidth, FormHeight, FormX, FormY, FormLabelGap, and FormLeadingGap are copied with the row. OnForm is 1 when the property is on the form and 0 when it is not. FormOrder is the form order. Empty FormWidth, FormHeight, FormX, FormY, FormLabelGap, or FormLeadingGap stores no size, position, or gap. Save writes those columns with the bag. Open adds a missing OnForm or form layout column. Existing rows receive OnForm 0, FormOrder 0, and empty form layout text. Open adds a missing Type, DecimalPlaces, Hidden, Units, or Locked column. Existing rows receive Type Number, DecimalPlaces 0, Hidden 0, empty Units, and Locked 0. On the open that adds Type, every row whose Name is Name is set to Text. A later open does not change a stored Type. The property Type column is Number, Text, CheckBox, Color, or Memo. Type selects the control. Text is one line. Number is a number. CheckBox is a checkbox. Color is a color. Memo is more than one line. Hidden 0 is shown. Hidden is not Input and is not a grid-column hide flag. A copy into ToolBag copies Type, DecimalPlaces, and Hidden with the row. The definitions dialog writes the Formula of the row named Scale Units and does not write InputUnits or Units. That write does not convert. A new instance copies Type and DecimalPlaces into GeometryBag. GeometryBag does not store Hidden. Save writes Type, DecimalPlaces, and Hidden with the bag. Any other missing column fails.

- ToolId TEXT NOT NULL
- Name TEXT NOT NULL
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
- OnForm INTEGER NOT NULL DEFAULT 0
- FormOrder INTEGER NOT NULL DEFAULT 0
- FormWidth TEXT NOT NULL DEFAULT ''
- FormHeight TEXT NOT NULL DEFAULT ''
- FormX TEXT NOT NULL DEFAULT ''
- FormY TEXT NOT NULL DEFAULT ''
- FormLabelGap TEXT NOT NULL DEFAULT ''
- FormLeadingGap TEXT NOT NULL DEFAULT ''
- Type TEXT NOT NULL DEFAULT 'Number'
- DecimalPlaces INTEGER NOT NULL DEFAULT 0
- Hidden INTEGER NOT NULL DEFAULT 0
- PRIMARY KEY (ToolId, Name)

## TemplateTab

Templates sub-tabs. Id stays the same for the life of the tab. IsDefaults is 1 on the Defaults tab and 0 on a custom tab. The Defaults name is Defaults. That tab is not renamed or deleted. It is shown only when Preference show-defaults-tab is 1. SortOrder is the tab order.

- Id TEXT NOT NULL PRIMARY KEY
- Name TEXT NOT NULL
- IsDefaults INTEGER NOT NULL
- SortOrder INTEGER NOT NULL
- Exclude INTEGER NOT NULL DEFAULT 0

Exclude is 1 when the tab is omitted from the custom-tool ComboBox. Any other value means the tab is listed. Exclude is created with DEFAULT 0. A missing Exclude column fails. The Defaults tab is omitted from that ComboBox either way.

The Defaults tab is inserted when no IsDefaults row exists. Id is defaults. Name is Defaults. IsDefaults is 1. SortOrder is 0. Exclude is 0.

## TemplateTabItem

One tool or one folder under a TemplateTab. A tool row sets ToolId and leaves FolderId empty. A folder row sets FolderId and leaves ToolId empty. Name is the folder title and is empty on a tool row. The tool title is the Result of the formula on the bag row whose Name is Name. The bag stores that formula. A custom tool reads that formula from ToolBag. A default tool reads that formula from DefaultProperty in the groups for that tool's type, the first Name row in that read order. The Templates list, the page tree, the summary, and the legend show that Result. A blank formula stays a blank Result. The Templates list reads that title from sqlite when the tabs load. A tool Properties Save reloads that list from sqlite. Cancel does not. ParentId empty is a root. A child sets ParentId to its parent FolderId. SortOrder is the order among siblings.

- TabId TEXT NOT NULL
- ToolId TEXT NOT NULL
- FolderId TEXT NOT NULL
- Name TEXT NOT NULL
- ParentId TEXT NOT NULL
- SortOrder INTEGER NOT NULL
- PRIMARY KEY (TabId, ToolId, FolderId)

The factory Linear tool is placed on the Defaults tab when that ToolId is missing there. ToolId is linear. No second default tool is inserted.

## ProjectTemplate

Header values. New Job copies them once into the job. Save pushes missing keys only. Existing job values are not overwritten. No key is deleted. No live push. An empty template is allowed. No code creates this table. Open checks the columns.

- Key TEXT NOT NULL PRIMARY KEY
- Value TEXT NOT NULL

## ProjectTemplatePrice

Unit prices. New Job copies them once into JobPrice. Save pushes missing keys only. Existing job values are not overwritten. No key is deleted. No live push. No code creates this table. Open checks the columns.

- Key TEXT NOT NULL PRIMARY KEY
- Value TEXT NOT NULL

## ItemTemplate

Future. No code creates, reads, or writes this table. A change pushes to every live Item with that TemplateId.

- Id TEXT NOT NULL PRIMARY KEY

## ItemTemplateBag

Future. No code creates, reads, or writes this table. The change writes each of these values onto every live Item with that TemplateId. An existing live value is overwritten. No key is deleted.

- TemplateId TEXT NOT NULL
- PropertyKey TEXT NOT NULL
- Value TEXT NOT NULL
- PRIMARY KEY (TemplateId, PropertyKey)

The push reads Item.Id and Item.TemplateId. It writes ItemBag.ItemId, ItemBag.PropertyKey, and ItemBag.Value.

## AdvancedGroupList

The Advanced Groups list. The app catalog owns this table. It is not in the job sqlite. Read and write create it when it is missing. An empty table receives eight locked rows, in this order, Locked 1, SortOrder 0 through 7: Item, Fill, Other, Work Breakdown Structure, Estimating, Takeoff Data, Size, Symbol Properties. A table that already has rows is not reseeded and is not filled by scanning AdvancedGroup values. Open does not require the table. PropertyCategory stays unused. One owner reads and writes the names and SortOrder. A blank name is refused. A name that already exists is refused. Comparison is ordinal. Locked 1 cannot be deleted. The Locked value is not updated from the manager. Add stores Locked 0 at the end. Delete of an unlocked name, in one transaction, sets DefaultProperty.AdvancedGroup and ToolBag.AdvancedGroup to Other where they equal that name, deletes the row, then rewrites SortOrder as 0..n-1. Other stays locked, so the destination cannot be removed. GeometryBag is not rewritten. An existing instance keeps its stored AdvancedGroup and goes stale. Reorder writes SortOrder for the same set of names. The manager reads again before it shows the rows. The Advanced grid groups by AdvancedGroup in this SortOrder. AdvancedTree.Show is the only apply point. It reads this table and does not write it. A stored AdvancedGroup that is not in the table sorts after the stored names, by ordinal name.

- Name TEXT NOT NULL PRIMARY KEY
- Locked INTEGER NOT NULL
- SortOrder INTEGER NOT NULL

## DefaultProperty

The default property set. Group and Name are the key. AdvancedGroup is the Advanced grid group. A seeded _Item row stores Item. A seeded _Takeoff Item, _Line, _Linear, _Area, or _Count row stores Takeoff Data. A seeded _Assembly or _Part row stores Estimating. A seeded _Job row stores Job. A missing column other than OnForm, the form layout columns, Type, DecimalPlaces, Hidden, Units, and Locked fails. The common stored columns are Name, Formula, Input Units, Output Units, Lock, Lightbulb, and AdvancedGroup. Input Units is InputUnits. Output Units is Units. Lock is Locked. Lightbulb is Input. Changing Input Units stores that same text in Units. Output Units can later store a different text. That write does not convert. A Number Result is the formula value converted from Input Units to Output Units. The shown Result uses DecimalPlaces digits after the point. Round(value) uses 0 digits. Round(value, places) uses that digit count when places is 0 through 15. The outermost Round overrides DecimalPlaces. A Round whose place count is outside that range is not a number. DecimalPlaces does not change the number a lookup reads. A Text Result is the join and is not converted. The same unit text on both sides leaves the number unchanged. An empty Input Units or Output Units reads as the Formula of the row named Scale Units in that bag. That read does not convert. An empty Scale Units Formula leaves the number unchanged. $ on either side leaves the number unchanged. Scale Units on either side leaves the number unchanged unless the target is an existing instance, the job folder is non-empty, every section has a non-empty PageId, and every distinct page has a positive finite page scale. Zero sections, a catalog target, an item, or a new instance is not a usable scale. A usable scale converts Scale Units as FT. The feet-per-paper-inch rate is not applied. Otherwise only IN, FT, YD, MI, MM, CM, M, and KM convert. Any other text leaves the number unchanged. Type picks the reading. Text, CheckBox, Color, and Memo join [Name] and the characters typed outside brackets. Number math uses numbers, +, -, *, /, parentheses, and [Name]. [Name] is the only lookup. A Number lookup uses the referenced number before conversion. A Text lookup uses the referenced Result. The conversion is not stored. Lightbulb is the visibility flag. Hiding or showing rows by that flag does not write Input. Group is stored only on DefaultProperty. Result is computed and is not stored.

When the table has no rows, every row is replaced from artifacts/default-properties.csv. The same name may appear in more than one group. The system primitives !LinearTotal, !PointCount, and !SegmentCount are in group _Takeoff Item. Their ValueType is Number. Input is 0. Locked is 1. Formula and Units are empty. AdvancedGroup is Takeoff Data. The takeoff engine hardcodes those three names and does not read them from DefaultProperty. The stored skip is those three exact names. A name that only starts with ! is not skipped and is not a primitive. A seeded primitive row is stored and is read-only in the Developer grid and on an item Advanced grid. A system primitive is not deleted. On form stays writable on an item Advanced grid. The Developer grid does not edit On form. A locked row is not edited or deleted from Developer or from an item Advanced grid except the Lock cell, and except On form on an item Advanced grid. Other seeded ValueTypes are Number for Qty, Cost, Markup, Price, Area, Length, and Count fields, and Text otherwise. Unit, Units, InputUnits, InputCondition, and FormPlacement are empty on a seeded row. Formula is empty on a seeded row except the Name row. Unit, InputCondition, and FormPlacement are intentionally unused. No screen reads or edits them. Copying a tool bag copies those empty values. GeometryBag does not store them. A seeded Name row stores OnForm 1 and FormOrder 0. A seeded Color row stores OnForm 1 and FormOrder 1. A seeded Takeoff row stores OnForm 1 and FormOrder 2. Every other seeded row stores OnForm 0, FormOrder 0, and empty form layout text. Open adds a missing OnForm or form layout column. Existing rows receive OnForm 0, FormOrder 0, and empty form layout text. Open adds a missing Type, DecimalPlaces, Hidden, Units, or Locked column. Existing rows receive Type Number, DecimalPlaces 0, Hidden 0, empty Units, and Locked 0. On the open that adds Type, every row whose Name is Name is set to Text. A later open does not change a stored Type. The property Type column is Number, Text, CheckBox, Color, or Memo. Type selects the control. Text is one line. Number is a number. CheckBox is a checkbox. Color is a color. Memo is more than one line. Hidden 0 is shown. Hidden is not Input and is not a grid-column hide flag. A seeded Name row stores Type Text. Every other seeded row stores Type Number, DecimalPlaces 0, and Hidden 0. A copy into ToolBag copies Type, DecimalPlaces, and Hidden with the row. The definitions dialog writes the Formula of the row named Scale Units and does not write InputUnits or Units. That write does not convert. A new instance copies Type and DecimalPlaces into GeometryBag. GeometryBag does not store Hidden. Save of a default item writes Type, DecimalPlaces, and Hidden with the bag. The Formula of the row whose Name is Name is the default item name. The Name row's Formula is Linear. That is the fresh-catalog item name. A catalog that already has rows is not reseeded and is not backfilled from the csv. The Type default is applied only when the Type column is added. That save does not write a name column. GeometryBag stores the copied Type and DecimalPlaces and does not store Hidden. An instance save does not write DecimalPlaces, Type, or Hidden. Formula text names properties by Name. Type selects which groups a new instance or a new custom tool copies. Linear receives _Item, _Takeoff Item, _Line, and _Linear. Area receives _Item, _Takeoff Item, and _Area. Count receives _Item, _Takeoff Item, and _Count. Segment receives _Item, _Takeoff Item, _Line, and _Segment. Assembly receives _Item and _Assembly. Part receives _Item and _Part. Job receives _Job. Item receives _Item. A type outside that map receives no rows. A new instance of the default tool copies the rows in its Type's groups once into GeometryBag, including OrderIndex, and skips those three names. The DefaultProperty read sorts _Item, _Takeoff Item, _Line, _Linear, _Area, _Count, _Assembly, _Part, and _Job, then every other group. That sort omits _Segment. The Developer tab is always available. It shows the rows grouped by Group. The Developer tab reads with Read. It passes a definition target and a key and does not name a table or choose a bag. DefinitionKeys supplies those pairs. A definition write goes through WriteDefinition. Developer New writes a missing key through WriteDefinition and does not write when that key already exists. Developer Delete deletes that one DefaultProperty row through DeleteDefinition. A rename or group move writes the new target and key through WriteDefinition, then DeleteDefinition removes the old row. Those writes do not touch ToolBag or GeometryBag. A definition write does not update existing ToolBags. An explicit Push does. Existing instances are not updated and go stale. Copy at create stays. A default-tool Properties Save may insert or delete a DefaultProperty row in that type's groups through SaveTool. That save does not update existing ToolBags. Types that already read a shared group see the new or removed row on the next open. That is the existing shared-group read, not a copy into another bag. A new instance copies the current bag at create time. There is no docked properties inspector and no Advanced ribbon tab. The Developer grid Group cell is a dropdown of the known groups; free-text group names are not allowed.

- Group TEXT NOT NULL
- Name TEXT NOT NULL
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
- OnForm INTEGER NOT NULL DEFAULT 0
- FormOrder INTEGER NOT NULL DEFAULT 0
- FormWidth TEXT NOT NULL DEFAULT ''
- FormHeight TEXT NOT NULL DEFAULT ''
- FormX TEXT NOT NULL DEFAULT ''
- FormY TEXT NOT NULL DEFAULT ''
- FormLabelGap TEXT NOT NULL DEFAULT ''
- FormLeadingGap TEXT NOT NULL DEFAULT ''
- Type TEXT NOT NULL DEFAULT 'Number'
- DecimalPlaces INTEGER NOT NULL DEFAULT 0
- Hidden INTEGER NOT NULL DEFAULT 0
- PRIMARY KEY (Group, Name)
