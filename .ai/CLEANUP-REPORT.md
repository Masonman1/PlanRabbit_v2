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
