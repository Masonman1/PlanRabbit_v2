# Cleanup report

## Cross-host behavior

src/Workbench.Editor/MainWindow.PageTree.OverlaySlot.cs FillOverlayColumns and FillInstanceColumns call FitSlot, a second apply of the slot fit on the page tree.

## One concern per file

src/Workbench.Data/AppCatalog.cs CopyLinear inserts a linear ToolTemplate and its ToolBag, a second concern in the template-tab file.
src/Workbench.Data/GeometryStore.WriteInstance.cs WritePageVisible, WriteInstanceVisible, WritePageSectionsVisible, and ReadPageVisible read and write GeometryInstancePage visibility, a second concern in the instance-write file.
src/Workbench.Data/JobStore.Move.cs SaveProperties writes the open job's number, name, and description and renames its folder, a second concern in the move-job file.
src/Workbench.Data/JobStore.Open.cs PageIds reads the Page table, a second concern in the job-open file.
src/Workbench.Data/PageStore.Rename.cs List reads the page catalog for the tree, tabs, and page open, a second concern in the rename file.
src/Workbench.Editor/MainWindow.PageTree.Select.cs ClearShownPage closes every sheet tab and drops the page image, a second concern in the selection file.
src/Workbench.Editor/Page/TitleBand.cs DropPageFiles clears the shown page image and the prefetch cache when a job or tab releases the sheet, a second concern in the title-band file.
src/Workbench.Editor/Record/SheetView.GeometryRecordTyped.cs OnContentChanged attaches arc, box, finish, freehand, and pointer-move recording input, a second concern in the typed-point file.
src/Workbench.Editor/Scale/ScalePresets.cs ScalePageId resolves the active page id from the shown page or the open place, a second concern in the scale-preset file.
src/Workbench.Editor/Scale/ScalePresets.cs ViewToPage converts a view point to a page point for recording, selection, paste, and the other sheet gestures, a second concern in the scale-preset file.

## Compatibility/dual path

src/Workbench.Data/AppCatalog.cs EnsureTemplateTabs adds Exclude with ALTER TABLE when the column is missing, which migrates an older TemplateTab into the current shape.
src/Workbench.Editor/Catalog/CopyTool.cs IsDefault treats a tool as a default when IsDefault is not 0 or when its id is linear, so the id rule stays live beside the flag.
src/Workbench.Editor/Catalog/SaveDefaultTool.cs IsDefault treats a tool as a default when IsDefault is not 0 or when its id is linear, so the id rule stays live beside the flag.
src/Workbench.Editor/Job/BlankPage.xaml.cs Presets stores Architectural 1/8" = 1' 0" as 1.5 feet per paper inch, and the scale list stores that caption as 8, so both rates stay live.
src/Workbench.Editor/Page/Legend.cs LegendRows adds one Linear row per on-sheet section when LoadLegendInstances returns null, a fallback that keeps that legend beside the instance legend.
src/Workbench.Editor/Properties/FormDialog.xaml.cs Checked reads a stored true as checked, and AcceptClick writes 1 or 0.
src/Workbench.Editor/Tool/MainWindow.ToolPick.cs IsDefault treats a tool as a default when IsDefault is not 0 or when its id is linear, and PreferDefault keeps that id when another default is present, so the id rule stays live beside the flag.

## Dead code

src/Workbench.Data/AppCatalog.Items.cs SaveItemTemplate is an unused method.
src/Workbench.Data/AppCatalog.Items.cs PushLive is an unused method.
src/Workbench.Data/AppCatalog.Items.cs PushJob is an unused method.
src/Workbench.Data/AppCatalog.Items.cs The ItemBagRow.PropertyKey getter is an unused method.
src/Workbench.Data/AppCatalog.Items.cs The ItemBagRow.PropertyKey setter is an unused method.
src/Workbench.Data/AppCatalog.Keys.cs SavePropertyKey is an unused method.
src/Workbench.Data/AppCatalog.Keys.cs SaveDefinition is an unused method.
src/Workbench.Data/AppCatalog.Keys.cs LookupDefinition is an unused method.
src/Workbench.Data/AppCatalog.Keys.cs IsDefinitionKind is an unused method.
src/Workbench.Data/AppCatalog.Project.cs Save is an unused method.
src/Workbench.Data/AppCatalog.Project.cs Upsert is an unused method.
src/Workbench.Data/AppCatalog.Scaffold.cs CopyDefaultLinear is an unused method.
src/Workbench.Data/AppCatalog.Tools.cs CopyDefault is an unused method.
src/Workbench.Data/AppCatalog.Tools.cs LoadBag is an unused method.
src/Workbench.Data/AppStore.Registry.cs Remove is an unused method.
src/Workbench.Data/Assembly.Write.cs The Assembly constructor is an unused method.
src/Workbench.Data/Assembly.Write.cs Write is an unused method.
src/Workbench.Data/Assembly.Write.cs Open is an unused method.
src/Workbench.Data/Assembly.Write.cs RequireColumns is an unused method.
src/Workbench.Data/Item.Write.cs The Item constructor is an unused method.
src/Workbench.Data/Item.Write.cs Write is an unused method.
src/Workbench.Data/Item.Write.cs Open is an unused method.
src/Workbench.Data/Item.Write.cs RequireColumns is an unused method.
src/Workbench.Data/JobStore.WriteBag.cs PushMissing is an unused method.
src/Workbench.Data/PageGroup.Move.cs The PageGroupPageRow.Title getter is an unused method.
src/Workbench.Data/PageGroup.Move.cs The PageGroupPageRow.GroupName getter is an unused method.
src/Workbench.Domain/GeometryInstance.cs The Visible getter is an unused method.
src/Workbench.Domain/GeometryInstance.cs The Visible setter is an unused method.
src/Workbench.Domain/Store.cs The IsDefault getter is an unused method.
src/Workbench.Editor/Catalog/AddProperty.cs Show is an unused method.
src/Workbench.Editor/Catalog/AddProperty.cs TryAdd is an unused method.
src/Workbench.Editor/Catalog/AddProperty.cs Write is an unused method.
src/Workbench.Editor/Catalog/AddProperty.cs Resolve is an unused method.
src/Workbench.Editor/Catalog/AddProperty.cs Open is an unused method.
src/Workbench.Editor/Catalog/AddProperty.cs The AskDialog constructor is an unused method.
src/Workbench.Editor/Catalog/AddProperty.cs AskDialog.Body is an unused method.
src/Workbench.Editor/Catalog/AddProperty.cs AskDialog.Caption is an unused method.
src/Workbench.Editor/Catalog/AddProperty.cs AskDialog.AcceptClick is an unused method.
src/Workbench.Editor/Catalog/CopyTool.cs Show is an unused method.
src/Workbench.Editor/Catalog/CopyTool.cs Copy is an unused method.
src/Workbench.Editor/Catalog/CopyTool.cs InsertCopy is an unused method.
src/Workbench.Editor/Catalog/CopyTool.cs IsDefault is an unused method.
src/Workbench.Editor/Catalog/CopyTool.cs Resolve is an unused method.
src/Workbench.Editor/Catalog/CopyTool.cs Open is an unused method.
src/Workbench.Editor/Catalog/CopyTool.cs The AskDialog constructor is an unused method.
src/Workbench.Editor/Catalog/CopyTool.cs The AskDialog.Copied getter is an unused method.
src/Workbench.Editor/Catalog/CopyTool.cs The AskDialog.Copied setter is an unused method.
src/Workbench.Editor/Catalog/CopyTool.cs AskDialog.Body is an unused method.
src/Workbench.Editor/Catalog/CopyTool.cs AskDialog.AcceptClick is an unused method.
src/Workbench.Editor/Catalog/SaveDefaultTool.cs Save is an unused method.
src/Workbench.Editor/Catalog/SaveDefaultTool.cs SaveFormula is an unused method.
src/Workbench.Editor/Catalog/SaveDefaultTool.cs PushMissing is an unused method.
src/Workbench.Editor/Catalog/SaveDefaultTool.cs IsDefault is an unused method.
src/Workbench.Editor/Catalog/SaveDefaultTool.cs Resolve is an unused method.
src/Workbench.Editor/Catalog/SaveDefaultTool.cs Open is an unused method.
src/Workbench.Editor/Guide/SheetView.GeometryGuide.cs _openBox is an unused field.
src/Workbench.Editor/Job/LastPage.cs Read is an unused method.
src/Workbench.Editor/List/ListArmInstance.cs AttachListArm is an unused method.
src/Workbench.Editor/MainWindow.PageTree.Open.cs _pageTreePlace is an unused field.
src/Workbench.Editor/Page/SheetView.PageTransform.cs The ViewTransform getter is an unused method.
src/Workbench.Editor/Record/SheetView.GeometryFinishClick.cs GeometryFinishClick is an unused method.
src/Workbench.Editor/Record/SheetView.RecordingState.cs PlacePoint is an unused method.
src/Workbench.Editor/Tool/MainWindow.ToolArm.cs The Draft getter is an unused method.
src/Workbench.Editor/Tool/MainWindow.ToolArm.cs ToolArm is an unused method.

## Metrics tool walk

src/Workbench.Data/AppCatalog.Items.cs ItemBagRow.PropertyKey is an unused property.
src/Workbench.Data/AppCatalog.Items.cs ItemBagRow.Value is an unused property.
src/Workbench.Data/AppCatalog.Items.cs PushJob is an unused method.
src/Workbench.Data/AppCatalog.Items.cs PushLive is an unused method.
src/Workbench.Data/AppCatalog.Items.cs SaveItemTemplate is an unused method.
src/Workbench.Data/AppCatalog.Keys.cs IsDefinitionKind is an unused method.
src/Workbench.Data/AppCatalog.Keys.cs LookupDefinition is an unused method.
src/Workbench.Data/AppCatalog.Keys.cs SaveDefinition is an unused method.
src/Workbench.Data/AppCatalog.Keys.cs SavePropertyKey is an unused method.
src/Workbench.Data/AppCatalog.Project.cs Save is an unused method.
src/Workbench.Data/AppCatalog.Project.cs Upsert is an unused method.
src/Workbench.Data/AppCatalog.Scaffold.cs CopyDefaultLinear is an unused method.
src/Workbench.Data/AppCatalog.Tools.cs CopyDefault is an unused method.
src/Workbench.Data/AppCatalog.Tools.cs LoadBag is an unused method.
src/Workbench.Data/AppStore.Registry.cs Remove is an unused method.
src/Workbench.Data/Assembly.Write.cs Open is an unused method.
src/Workbench.Data/Assembly.Write.cs RequireColumns is an unused method.
src/Workbench.Data/Assembly.Write.cs The Assembly constructor is an unused method.
src/Workbench.Data/Assembly.Write.cs Write is an unused method.
src/Workbench.Data/Assembly.Write.cs _databasePath is an unused field.
src/Workbench.Data/Ingest.CopyPdf.cs CopiedPlan.Created is an unused property.
src/Workbench.Data/Ingest.WriteTiff.cs PageRow.Rotation is an unused property.
src/Workbench.Data/Item.Write.cs Open is an unused method.
src/Workbench.Data/Item.Write.cs RequireColumns is an unused method.
src/Workbench.Data/Item.Write.cs The Item constructor is an unused method.
src/Workbench.Data/Item.Write.cs Write is an unused method.
src/Workbench.Data/Item.Write.cs _databasePath is an unused field.
src/Workbench.Data/JobStore.WriteBag.cs PushMissing is an unused method.
src/Workbench.Data/PageGroup.Move.cs GroupName is an unused property.
src/Workbench.Data/PageGroup.Move.cs Title is an unused property.
src/Workbench.Domain/GeometryInstance.cs Visible is an unused property.
src/Workbench.Domain/Store.cs IsDefault is an unused property.
src/Workbench.Editor/Catalog/AddProperty.cs AskDialog.AcceptClick is an unused method.
src/Workbench.Editor/Catalog/AddProperty.cs AskDialog.Body is an unused method.
src/Workbench.Editor/Catalog/AddProperty.cs AskDialog.Caption is an unused method.
src/Workbench.Editor/Catalog/AddProperty.cs AskDialog._key is an unused field.
src/Workbench.Editor/Catalog/AddProperty.cs AskDialog._label is an unused field.
src/Workbench.Editor/Catalog/AddProperty.cs AskDialog._refusal is an unused field.
src/Workbench.Editor/Catalog/AddProperty.cs AskDialog._toolId is an unused field.
src/Workbench.Editor/Catalog/AddProperty.cs AskDialog._type is an unused field.
src/Workbench.Editor/Catalog/AddProperty.cs AskDialog._unit is an unused field.
src/Workbench.Editor/Catalog/AddProperty.cs Open is an unused method.
src/Workbench.Editor/Catalog/AddProperty.cs Resolve is an unused method.
src/Workbench.Editor/Catalog/AddProperty.cs Show is an unused method.
src/Workbench.Editor/Catalog/AddProperty.cs The AskDialog constructor is an unused method.
src/Workbench.Editor/Catalog/AddProperty.cs TryAdd is an unused method.
src/Workbench.Editor/Catalog/AddProperty.cs Write is an unused method.
src/Workbench.Editor/Catalog/CopyTool.cs AskDialog.AcceptClick is an unused method.
src/Workbench.Editor/Catalog/CopyTool.cs AskDialog.Body is an unused method.
src/Workbench.Editor/Catalog/CopyTool.cs AskDialog.Copied is an unused property.
src/Workbench.Editor/Catalog/CopyTool.cs AskDialog._name is an unused field.
src/Workbench.Editor/Catalog/CopyTool.cs AskDialog._tool is an unused field.
src/Workbench.Editor/Catalog/CopyTool.cs Copy is an unused method.
src/Workbench.Editor/Catalog/CopyTool.cs InsertCopy is an unused method.
src/Workbench.Editor/Catalog/CopyTool.cs IsDefault is an unused method.
src/Workbench.Editor/Catalog/CopyTool.cs Open is an unused method.
src/Workbench.Editor/Catalog/CopyTool.cs Resolve is an unused method.
src/Workbench.Editor/Catalog/CopyTool.cs Show is an unused method.
src/Workbench.Editor/Catalog/CopyTool.cs The AskDialog constructor is an unused method.
src/Workbench.Editor/Catalog/SaveDefaultTool.cs IsDefault is an unused method.
src/Workbench.Editor/Catalog/SaveDefaultTool.cs Open is an unused method.
src/Workbench.Editor/Catalog/SaveDefaultTool.cs PushMissing is an unused method.
src/Workbench.Editor/Catalog/SaveDefaultTool.cs Resolve is an unused method.
src/Workbench.Editor/Catalog/SaveDefaultTool.cs Save is an unused method.
src/Workbench.Editor/Catalog/SaveDefaultTool.cs SaveFormula is an unused method.
src/Workbench.Editor/Guide/SheetView.GeometryGuide.cs _openBox is an unused field.
src/Workbench.Editor/Job/LastPage.cs Read is an unused method.
src/Workbench.Editor/List/ListArmInstance.cs AttachListArm is an unused method.
src/Workbench.Editor/MainWindow.PageTree.Open.cs _pageTreePlace is an unused field.
src/Workbench.Editor/Page/SheetView.PageOpen.cs The SheetView constructor (GeometryStore) is an unused method.
src/Workbench.Editor/Page/SheetView.PageTransform.cs ViewTransform is an unused property.
src/Workbench.Editor/Record/SheetView.GeometryFinishClick.cs GeometryFinishClick is an unused method.
src/Workbench.Editor/Record/SheetView.RecordingState.cs PlacePoint is an unused method.
src/Workbench.Editor/Tool/MainWindow.ToolArm.cs ToolArm is an unused method.

## Copied helper

src/Workbench.Data/AppCatalog.Items.cs PushJob copies the job-database open helper.
src/Workbench.Data/AppCatalog.Open.cs RequireColumns copies the column-check helper.
src/Workbench.Data/AppCatalog.Project.cs Upsert copies the bag-row execute helper.
src/Workbench.Data/Assembly.Write.cs RequireColumns copies the column-check helper.
src/Workbench.Data/GeometryStore.EnsureSchema.cs RequireColumns copies the column-check helper.
src/Workbench.Data/Ingest.BlankPage.cs OpenJob copies the job-database open helper.
src/Workbench.Data/Ingest.WriteTiff.cs InsertPages copies the job-database open helper.
src/Workbench.Data/Ingest.WriteTiff.cs RequireColumns copies the column-check helper.
src/Workbench.Data/Item.Write.cs RequireColumns copies the column-check helper.
src/Workbench.Data/JobFolder.Ensure.cs WriteJob copies the job-database open helper.
src/Workbench.Data/JobNumber.Next.cs IsJob copies CanOpen.
src/Workbench.Data/JobStore.Open.cs RequireColumns copies the column-check helper.
src/Workbench.Data/JobStore.WriteBag.cs The InsertMissing overload that opens project.sqlite copies the job-database open helper.
src/Workbench.Data/JobStore.WriteBag.cs The InsertMissing overload that runs one statement per bag row copies the bag-row execute helper.
src/Workbench.Data/OpenTab.cs Open copies the job-database open helper.
src/Workbench.Data/OpenTab.cs RequireColumns copies the column-check helper.
src/Workbench.Data/PageGroup.Move.cs Connect copies the job-database open helper.
src/Workbench.Data/PageGroup.Move.cs RequireColumns copies the column-check helper.
src/Workbench.Data/PageGroup.Move.cs RequirePage copies the page-column helper.
src/Workbench.Data/PageOverlay.cs Absolute copies the job-file path helper.
src/Workbench.Data/PageOverlay.cs Open copies the job-database open helper.
src/Workbench.Data/PageOverlay.cs RequireColumns copies the column-check helper.
src/Workbench.Data/PageStore.Level.cs RequireColumns copies the column-check helper.
src/Workbench.Data/PageStore.Level.cs RequirePage copies the page-column helper.
src/Workbench.Data/PageStore.Rename.cs OpenRename copies the job-database open helper.
src/Workbench.Editor/Catalog/AddProperty.cs Caption copies the dialog-label helper.
src/Workbench.Editor/Catalog/AddProperty.cs Open copies the catalog connection helper.
src/Workbench.Editor/Catalog/AddProperty.cs Resolve copies the catalog-path helper.
src/Workbench.Editor/Catalog/CopyTool.cs IsDefault copies the default-tool helper.
src/Workbench.Editor/Catalog/CopyTool.cs Open copies the catalog connection helper.
src/Workbench.Editor/Catalog/CopyTool.cs Resolve copies the catalog-path helper.
src/Workbench.Editor/Catalog/SaveDefaultTool.cs IsDefault copies the default-tool helper.
src/Workbench.Editor/Catalog/SaveDefaultTool.cs Open copies the catalog connection helper.
src/Workbench.Editor/Catalog/SaveDefaultTool.cs Resolve copies the catalog-path helper.
src/Workbench.Editor/Job/OverlayPick.xaml.cs LoadChoices copies the overlay color list.
src/Workbench.Editor/Job/PageWindow.xaml.cs PagePath copies the job-file path helper.
src/Workbench.Editor/MainWindow.CustomTools.cs CustomToolRowReady copies the tool-row ready helper.
src/Workbench.Editor/MainWindow.PageTree.Instance.cs ActiveInstancePage copies the shown-page read in ScalePageId.
src/Workbench.Editor/MainWindow.PageTree.cs TiffPath copies the job-file path helper.
src/Workbench.Editor/MainWindow.Templates.cs TemplateToolRowReady copies the tool-row ready helper.
src/Workbench.Editor/Page/Legend.cs LegendPageId copies ScalePageId.
src/Workbench.Editor/Page/Legend.cs LegendPageIdFromPlace copies ScalePageIdFromPlace.
src/Workbench.Editor/Page/Legend.cs ReadLegendView copies ReadCalibrateView.
src/Workbench.Editor/Page/PageFitPan.cs AbsoluteTiff copies the job-file path helper.
src/Workbench.Editor/Page/RenamePages.cs Full copies the job-file path helper.
src/Workbench.Editor/Paint/SheetView.Crosshair.cs CrosshairInside copies the view-bounds helper.
src/Workbench.Editor/Paint/SheetView.MeasureCard.cs MeasureInside copies the view-bounds helper.
src/Workbench.Editor/Record/SheetView.GeometryRecordTyped.cs Caption copies the dialog-label helper.
src/Workbench.Editor/Select/SheetView.GeometryContext.cs InstanceForContext copies the instance lookup by stored section.
src/Workbench.Editor/Select/SheetView.GeometryEdgeContext.cs InstanceForEdge copies the instance lookup by stored section.
src/Workbench.Editor/Select/SheetView.GeometryPointEdit.cs InstanceForEdit copies the instance lookup by stored section.
src/Workbench.Editor/Select/SheetView.GeometryPointInsert.cs InsertPointFinite copies Finite.
src/Workbench.Editor/Select/SheetView.GeometryPointInsert.cs InstanceForInsert copies the instance lookup by stored section.
src/Workbench.Editor/Select/SheetView.GeometrySectionMove.cs MoveFinite copies the two-value finite check.
src/Workbench.Editor/Select/SheetView.GeometryVertexDrag.cs Finite copies the two-value finite check.
src/Workbench.Editor/Select/SheetView.GeometryVertexDrag.cs InstanceForDrag copies the instance lookup by stored section.

## Owner-column drift

src/Workbench.Data/Ingest.CopyPdf.cs The Owns cell is Page, and the file owns copying source PDFs into the plans folder.
src/Workbench.Data/Ingest.SplitBookmarks.cs The Owns cell is Page, and the file owns splitting one multi-page PDF into sheet-range PDFs from bookmarks.
src/Workbench.Editor/Guide/SheetView.GeometryGuide.cs The Owns cell is GeometrySection, and the file owns guideline dwell.
src/Workbench.Editor/Guide/SheetView.GeometryGuideLock.cs The Owns cell is GeometryDraft, and the file owns the guide-lock meeting on a guideline axis.
src/Workbench.Editor/Icons/Scaled16.png The Owns cell is Child and summary faces, and the file is the page-row scale badge.
src/Workbench.Editor/Job/NewJob.AddStore.cs The Owns cell is Job, and the file owns registering a store folder from New Job.
src/Workbench.Editor/List/ListArmInstance.cs The Owns cell is GeometryDraft, and the file owns arming an instance from a list-row click.
src/Workbench.Editor/List/ListOpenSheet.cs The Owns cell is GeometryInstance, and the file owns the instance-sheet window opened from a list row.
src/Workbench.Editor/List/ListRowFormat.cs The Owns cell is Page, and the file owns list-row length, swatch, and icon formatting.
src/Workbench.Editor/List/MainWindow.PageList.cs The Owns cell is GeometrySection, and the file owns the page list of instances.
src/Workbench.Editor/MainWindow.StatusBar.cs The Owns cell is Job, and the file owns the status-bar scale caption and the freehand, box, snap, and ortho toggles.
src/Workbench.Editor/MainWindow.xaml The Owns cell is Page, and the file owns the editor window shell.
src/Workbench.Editor/Page/Legend.cs The Owns cell is Page, and the file owns the on-sheet legend.
src/Workbench.Editor/Page/PageFitPan.cs The Owns cell is Page, and the file owns fit and pan of the page raster.
src/Workbench.Editor/Page/SheetView.LegendToggle.cs The Owns cell is Page, and the file owns the legend on/off toggle.
src/Workbench.Editor/Page/SheetView.PageOpen.cs The Owns cell is GeometryStore.LoadPage, and the file owns loading stored sections onto the sheet.
src/Workbench.Editor/Page/TitleBand.cs The Owns cell is Page, and the file owns title-band framing of the lower-right quadrant.
src/Workbench.Editor/Paint/SheetView.Crosshair.cs The Owns cell is GeometryDraft, and the file owns the crosshair that follows the pointer.
src/Workbench.Editor/Paint/SheetView.MeasureCard.cs The Owns cell is GeometryDraft, and the file owns the measure card.
src/Workbench.Editor/Paste/CopyDialog.cs The Owns cell is GeometryInstance, and the file owns the copy dialog.
src/Workbench.Editor/Paste/SheetView.GeometryPasteNew.cs The Owns cell is GeometryStore.WriteInstance, and the file owns new-instance paste.
src/Workbench.Editor/Paste/SheetView.GeometryPasteSame.cs The Owns cell is GeometryStore.WriteSection, and the file owns same-instance paste.
src/Workbench.Editor/Properties/InstanceSheet.Length.cs The Owns cell is GeometryBag, and the file owns the instance-sheet length row.
src/Workbench.Editor/Record/SheetView.GeometryFinishClick.cs The Owns cell is GeometryStore.WriteSection, and the file owns the finish gesture.
src/Workbench.Editor/Scale/SheetView.ScaleStore.cs The Owns cell is Page rate store, and the file owns applying a scale preset.
src/Workbench.Editor/Select/SheetView.GeometryDeleteKey.cs The Owns cell is GeometryStore.DeleteSection, and the file owns the Delete-key gesture.
src/Workbench.Editor/Snap/SheetView.Snap.cs The Owns cell is GeometrySection, and the file owns the vertex-snap switch.
src/Workbench.Editor/Snap/SheetView.SnapCrossing.cs The Owns cell is GeometrySection, and the file owns crossing snap.
src/Workbench.Editor/Snap/SheetView.SnapEdge.cs The Owns cell is GeometrySection, and the file owns edge snap.
src/Workbench.Editor/Snap/SheetView.SnapWinner.cs The Owns cell is GeometryDraft, and the file owns the snap winner.
src/Workbench.Editor/Tool/MainWindow.ToolPick.cs The Owns cell is GeometryDraft, and the file owns the linear tool pick.

## Schema consistency

src/Workbench.Data/GeometryStore.WriteInstance.cs Creates, reads, and writes table GeometryInstancePage columns InstanceId, PageId, and Visible, which SCHEMA.md does not name.

## Properties stretch

src/Workbench.Data/AppCatalog.cs EnsureTemplateTabs adds Exclude with ALTER TABLE when the column is missing, which migrates an older TemplateTab into the current shape.
src/Workbench.Data/GeometryStore.Visibility.cs ReadPageVisible returns an empty list when GeometryInstancePage is absent, a fallback that reads a job without that table as the current visibility list.
src/Workbench.Editor/MainWindow.PageTree.Open.cs _pageTreePlace is an unused field.
src/Workbench.Editor/Page/Legend.cs LegendRows adds one Linear row per on-sheet section when LoadLegendInstances returns null, a fallback that keeps that legend beside the instance legend.
src/Workbench.Editor/Properties/AdvancedTree.xaml.cs RefreshView is an unused method.
src/Workbench.Editor/Properties/AdvancedTree.xaml.cs Text is an unused method.
src/Workbench.Editor/Properties/FormFields.cs Bool reads a stored true as checked, and FormDialog.AcceptClick writes 1 or 0.
src/Workbench.Data/AppCatalog.Items.cs The Owns cell is ItemTemplate, and the file is an empty class.
src/Workbench.Data/AppCatalog.Layers.cs ComposeDefaults writes PropertyField, PropertyKey, Definition, ToolTemplate, ToolBag, item, and project rows from the layers, a second concern in the layer-property file.
src/Workbench.Data/Assembly.Write.cs The Owns cell is Assembly, and the file is an empty class.
src/Workbench.Data/GeometryStore.WriteInstance.cs EnsureInstancePage creates GeometryInstancePage, a second concern in the instance-write file.
src/Workbench.Data/Item.Write.cs The Owns cell is Item, and the file is an empty class.
src/Workbench.Data/JobStore.Open.cs PageIds reads the Page table, a second concern in the job-open file.
src/Workbench.Data/JobStore.Open.cs JobFile resolves a stored page file path against the open job folder, a second concern in the job-open file.
src/Workbench.Data/PageStore.Rename.cs List reads the page catalog for the tree, tabs, and page open, a second concern in the rename file.
src/Workbench.Editor/Catalog/AddProperty.cs The Owns cell is PropertyKey, and the file is an empty class.
src/Workbench.Editor/Catalog/CopyTool.cs The Owns cell is ToolTemplate, and the file is an empty class.
src/Workbench.Editor/MainWindow.PageTree.Select.cs ClearShownPage closes every sheet tab and drops the page image, a second concern in the selection file.
src/Workbench.Editor/MainWindow.Properties.cs RememberFormLayout stores the form order, shown keys, and field sizes, a second concern in the properties-ribbon file.
src/Workbench.Editor/MainWindow.xaml The Owns cell is Page, and the file owns the editor window shell.
src/Workbench.Editor/Page/Legend.cs The Owns cell is Page, and the file owns the on-sheet legend.
src/Workbench.Editor/Page/PageFitPan.cs The Owns cell is Page, and the file owns fit and pan of the page raster.
src/Workbench.Editor/Properties/FormFields.cs has 1593 lines and holds one concern.
src/Workbench.Editor/Tool/MainWindow.ToolPick.cs The Owns cell is GeometryDraft, and the file owns the linear tool pick.
src/Workbench.Data/PageGroup.Move.cs RequirePage copies the page-column helper.
src/Workbench.Data/PageStore.Level.cs RequirePage copies the page-column helper.
src/Workbench.Editor/Catalog/SaveDefaultTool.cs IsDefault copies the default-tool helper.
src/Workbench.Editor/MainWindow.CustomTools.cs CustomToolRowReady copies the tool-row ready helper.
src/Workbench.Editor/MainWindow.Templates.cs TemplateToolRowReady copies the tool-row ready helper.
src/Workbench.Editor/Page/Legend.cs ReadLegendView copies ReadCalibrateView.
src/Workbench.Editor/Select/SheetView.GeometrySectionMove.cs InstanceForMove copies the instance lookup by stored section.
src/Workbench.Data/Assembly.Write.cs SCHEMA.md names table Assembly, and no code creates, reads, or writes it.
src/Workbench.Data/Assembly.Write.cs SCHEMA.md names table AssemblyBag, and no code creates, reads, or writes it.
src/Workbench.Data/GeometryStore.Visibility.cs Reads and writes table GeometryInstancePage columns InstanceId, PageId, and Visible, which SCHEMA.md does not name.
src/Workbench.Data/GeometryStore.WriteInstance.cs Creates table GeometryInstancePage columns InstanceId, PageId, and Visible, which SCHEMA.md does not name.
src/Workbench.Data/Item.Write.cs SCHEMA.md names table Item, and no code creates, reads, or writes it.
src/Workbench.Data/Item.Write.cs SCHEMA.md names table ItemBag, and no code creates, reads, or writes it.
Cross-host behavior: none

## Single-store rewrite

Dead code:
src/Workbench.Editor/Properties/AdvancedTree.xaml.cs PropertyNode.CanRename is an unused property.
src/Workbench.Editor/Properties/AdvancedTree.xaml.cs PropertyNode.JobLevel is an unused property.
Compatibility/dual path:
src/Workbench.Editor/Properties/AdvancedTree.xaml.cs Load and ReadFormulas read Property, and the same type still writes PropertyKey, Definition, PropertyField, and PropertyCategory, so both authoring stores stay live.
src/Workbench.Editor/Properties/FormFields.Bool.cs Matches treats ValueType bool and checkbox as the same check box, so both type names stay live.
One concern per file: none
Owner-column drift: none
Copied helper: none
Schema consistency: none
Cross-host behavior: none
