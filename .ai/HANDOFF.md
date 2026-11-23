# Page-tree construction

One `HierarchicalDataTemplate` on `SlotTreeView` in `src/Workbench.Editor/Tree/SlotTreeView.xaml` is the header for every node. `PageTree`, `CustomToolTree`, and each Templates sub-tab host that tree. Kind-specific chrome is added when `RowReady` runs. `PageRowReady` in `src/Workbench.Editor/MainWindow.PageTree.Overlay.cs` calls `FillTreeRow`, then `PlacePageVisible`. The row pin and indent-slot align run in `src/Workbench.Editor/Tree/SlotTreeView.Align.cs`. Hover runs in `src/Workbench.Editor/Tree/SlotTreeView.Hover.cs`. Folder edit runs in `src/Workbench.Editor/Tree/SlotTreeView.Edit.cs`. Drag reparent runs in `src/Workbench.Editor/Tree/SlotTreeView.Drag.cs`. The row pipeline and shared tree helpers stay in `src/Workbench.Editor/Tree/SlotTreeView.cs`.

## ItemTemplate

`NodeRow` is a `Border`. Its child is an unnamed `Grid` with three columns.

- Column 0, width 0. `Canvas` `NodeSlot`, width 19, height 0, left and top aligned, transparent background, `IsHitTestVisible` false, `ClipToBounds` false. The template leaves it empty.
- Column 1, star. An unnamed `Grid` with no column definitions. It holds `TextBlock` `NodeLabel` (`Text` bound to `Name`, character ellipsis, no wrap) and `TextBox` `NodeEdit` (`Text` bound to `EditText`, `Visibility` collapsed, `IsVisibleChanged` `EditVisible`, `PreviewKeyDown` `EditKey`). The two overlap in the same cell.
- Column 2, auto. `Grid` `NodeCluster`, right and center aligned. Its only child is horizontal `StackPanel` `NodeRight`, right and center aligned. The template leaves `NodeRight` empty.

Triggers on the template:

- `IsEditing` true collapses `NodeLabel` and shows `NodeEdit`.
- `SlotTreeView.IsHot` on `NodeRow` sets the row background to `SystemColors.InactiveSelectionHighlightBrush` and the label foreground to `SystemColors.InactiveSelectionHighlightTextBrush`.
- `IsSelected` true sets the row background to `SystemColors.HighlightBrush` and the label foreground to `SystemColors.HighlightTextBrush`.

`SlotTreeView` replaces the highlight and inactive-selection brushes with transparent when it loads, and both highlight text brushes with `SystemColors.ControlTextColor`.

The template declares no `SharedSizeGroup`. `PageTree.ItemContainerStyle` is the `PageTreeLines` style from `src/Workbench.Editor/PageTreeLines.xaml`. It collapses a `TreeViewItem` when `SearchShown` is false. The header template is unchanged. An expanded item draws a vertical line down the center of its expander column, from the expander center through its children. Each item whose parent is a `TreeViewItem` draws a horizontal stub from that line to the center of its own expander. The lines sit in the indent column, behind the expander.

## Sites that change a TreeViewItem after the template is applied

`Pin` in `src/Workbench.Editor/Tree/SlotTreeView.Align.cs` walks from `NodeRow` to its `TreeViewItem`. On each `Border` named `Bd` it sets `Grid.ColumnSpan` to 2. On each `ContentPresenter` it sets `HorizontalAlignment` to stretch. On the item's first visual child, when that child is a `Grid` with at least three columns, it sets column 1 to star and column 2 to 0. It adds nothing and removes nothing.

`WatchRow` in `src/Workbench.Editor/Tree/SlotTreeView.Align.cs` runs after `RowReady`. The first time it sees a row it stores the row through `TrackRow` in `src/Workbench.Editor/Tree/SlotTreeView.Hover.cs`, subscribes `LayoutUpdated` and `Unloaded`, and calls `AlignRow`. A later pass calls `AlignRow` again. It does not call `EnsureInstanceTree`. The host fills the slot in `RowReady` before that align.

`EnsureInstanceTree` in `src/Workbench.Editor/MainWindow.PageTree.Instance.Tick.cs` runs from `OnInitialized` in that file. It hooks the tree source, `PageItems` collection changes, activation, and `CompositionTarget.Rendering`, then queues `SyncInstanceStructure`.

`AlignRow` finds `NodeSlot` and the row's `TreeViewItem`. The anchor is that item's parent `TreeViewItem`, or the item itself when it has no parent item. `TryExpanderColumn` reads the template part named `Expander` and takes column 0 of that expander's parent grid. The slot width becomes that column's `ActualWidth`, the slot height becomes the row height, and the slot's left margin becomes the expander column's X in the row's coordinates. `Tag` becomes that width. `FitSlotButton`, when the slot has one child, sets that child to 16 by 16, `Canvas.Left` 0, and `Canvas.Top` so the 16-pixel child is centered in the slot. These methods add nothing and remove nothing.

`FillTreeRow` returns unless the node kind is overlay or instance and the five-column grid is absent. `FillOverlayColumns` and `FillInstanceColumns` then build the child row. `UseChildColumns` removes the name `Grid` and `NodeCluster` from the template host and adds the five-column grid described below. `AddChildTotal`, `AddChildSwatch`, and `AddChildVisible` add the total, swatch, and visibility toggle. `FillOverlayColumns` stores the swatch and the toggle on `OverlayNodeInfo`. `FillInstanceColumns` stores them on `InstanceNodeInfo`. The visibility toggle is the rightmost control. The overlay path adds one `Button` to `NodeSlot`. `FillInstanceColumns` calls `ToolRow`, which adds one `Image` to `NodeSlot`. Both children are created collapsed, and both have `ShowOnHover` set. `ToolRow` also attaches the instance Properties menu.

`PlacePageVisible` in `src/Workbench.Editor/MainWindow.PageTree.Face.cs` returns unless the kind is page and `Id` is non-empty. `EnsurePageSheet` adds two column definitions and the `PageSheet` image to the name grid. `EnsurePageFace` adds `Grid` `PageFace` to `NodeRight`. `EnsurePageVisible` adds `ToggleButton` `PageVisible` to `PageFace`. `EnsurePageScale` adds `Image` `PageScale` to `PageFace`. Each `Ensure*` returns the existing named element on a later pass, so the second pass adds nothing.

`ShowPageVisible`, `ShowPageScale`, and `ApplyPageFace` change checked state, icon content, and visibility. `ApplyHot` in `src/Workbench.Editor/Tree/SlotTreeView.Hover.cs` shows an indent-slot child that has `ShowOnHover` and sets that slot's `IsHitTestVisible` while the row is hot. `ApplyInstanceFace` and `PaintInstanceCluster` in `src/Workbench.Editor/MainWindow.PageTree.Instance.Face.cs` change the instance name, total text, swatch brush, and visibility checked state. `ApplyInstanceMark` changes the start-stop icon. `ApplyPageOverlays` sets `OverlayNodeInfo.VisibleToggle.IsChecked` from `Visible`. `ApplyOverlayColor` sets the overlay swatch through `ListRowFormat.Swatch`. Those methods add nothing and remove nothing.

`SlotTreeView` owns the drag mark in `src/Workbench.Editor/Tree/SlotTreeView.Drag.cs`, the folder editor in `src/Workbench.Editor/Tree/SlotTreeView.Edit.cs`, and `IsHot` in `src/Workbench.Editor/Tree/SlotTreeView.Hover.cs`. `MainWindow.PageTree.Edit.cs` stores a new folder name through `PageGroup`. `MainWindow.PageTree.Expand.cs`, `MainWindow.PageTree.Select.cs`, `MainWindow.PageTree.TabView.cs`, and `MainWindow.PageTree.Menu.cs` read `TreeViewItem` containers or set `IsExpanded`. They do not add or remove header elements.

Folder rows receive `Pin` and an empty aligned `NodeSlot`. `FillTreeRow` and `PlacePageVisible` both return, so the header stays the template.

## Page row

`PlacePageVisible` runs after `FillTreeRow`. For a page, `FillTreeRow` returns, so `NodeCluster` and `NodeRight` stay in template column 2, and `NodeSlot` stays empty.

The page badge is `Image` `PageSheet`, source `PageSheet16.png` from `ListRowFormat.Icon`, in column 0 of the name grid (the template's column-1 grid, parent of `NodeLabel`). Its margin is `0,0,4,0`. `EnsurePageSheet` gives that grid an auto column and a star column, moves `NodeLabel` and `NodeEdit` to the star column, and puts `PageSheet` in the auto column.

The name is `NodeLabel` in that star column. `NodeEdit` stays in the same cell and is shown when `IsEditing` is true.

The visibility button and scaled badge are children of `Grid` `PageFace`, the only child of `NodeRight`. `PageFace` has two columns.

- Column 0, pixel width `PageFaceGap + PageFaceButton` (24), no shared-size group. `ToggleButton` `PageVisible`, 16 by 16, margin 0, `ListRowFormat.IconToggle`, column 0, horizontally and vertically centered. The 16 px button is centered in the column. `IconToggle` centers its `ContentPresenter` and supplies the borderless face. `ShowPageVisible` checks it when `PageChildrenShown` is true, sets the content to `Page_Visibility16.png` when checked and `Converted16_Off.png` when unchecked, and sets `Visibility` to visible when `page.Children.Count > 0` and collapsed otherwise.
- Column 1, pixel width `PageFaceGap + PageFaceButton` (24), no shared-size group. `Image` `PageScale`, source `Scaled16.png`, 16 by 16, margin 0, horizontally and vertically centered, column 1. `ShowPageScale` sets `Visibility` to visible when `PageStore.TryScale` returns true for the page id, and collapsed otherwise. The column keeps its width while the image is collapsed. After `SheetView.Scale` writes `PageScale`, it calls `ShowPageVisible` for that page id, which runs `ShowPageScale`.

`NodeSlot` on a page row has no child. `AlignRow` still sizes it to the anchor expander column.

## Child row

Overlay and instance rows take the same column rebuild. `UseChildColumns` removes the name grid and `NodeCluster` (and with it `NodeRight`) from the template host. It adds a new `Grid` in host column 1 with five columns: auto `ChildIcon`, star with no group, auto `ChildTotal`, 24 px `ChildColor`, and 24 px `ChildVisible`. The visibility toggle is the rightmost control. There is no empty trailing column. Host column 0 still holds `NodeSlot`. Host column 2 is empty after `NodeCluster` is removed.

The indent-slot control is the single child of `Canvas` `NodeSlot`. `AlignRow` places that canvas on the parent `TreeViewItem`'s expander column (the row's own expander column when the row is a root).

- Overlay: a `Button`, 16 by 16, `ListRowFormat.PlainButton`, content `ListRowFormat.Icon("ScaledPage16.png")`, `Tag` the node, `Click` `OverlayScaleRowClick`. It is created collapsed. `FillOverlayColumns` sets `ShowOnHover`. `ApplyHot` shows the button while the row is hot and collapses it otherwise, and sets the slot `IsHitTestVisible` to that same flag.
- Instance: an `Image` from `ListRowFormat.Icon("OnOffGreen16.png")`, `Tag` the node, hit-test visible, created collapsed, `PreviewMouseLeftButtonDown` `OnInstanceStartStopClick`. `FillInstanceColumns` sets `ShowOnHover`. `ApplyHot` shows the image while the row is hot and collapses it otherwise. `ApplyInstanceMark` in `src/Workbench.Editor/MainWindow.PageTree.Instance.Mark.cs` switches the source to `OnOffRed16.png` when `ArmedOnPage` is true, and back to `OnOffGreen16.png` otherwise. It does not change visibility. `ApplyInstanceFace` calls it.

The badge is a `Border` in shared column 0, hit-test invisible, margin `0,0,4,0`, holding one image. Overlay uses `Overlay16.png`. Instance uses `Linear16.png`.

The name is `NodeLabel` in the original name grid, which `UseChildColumns` reparents into shared column 1. `NodeEdit` stays in that same grid. `PlacePageVisible` returns for these kinds, so `PageSheet` is not added. `ApplyInstanceFace` sets an instance node's `Name` through `InstanceFaceName`. That text is `GeometryInstance.Name` when the string is non-empty, and `InstanceToolName` when it is empty. `SyncInstanceChildren` still assigns `InstanceToolName` when it adds the node. `PaintInstanceFaces` replaces that text in the same pass. A right-click on an instance row opens the Properties menu that ToolRow attached. A double-click on that row calls `EditInstanceProperties`. A single click still only selects. `EditInstanceProperties` in `MainWindow.PageTree.Instance.Properties.cs` calls `FormOpener.Show` for that page-tree child. Takeoff / Qty is read-only and shows the page total, `ListRowFormat.FormatLength` of `PageListLength` for the sections on that row's page. Confirm writes the name and bag through `WriteInstance`, including when the instance already has sections, and does not write Takeoff. An empty name keeps the current name. Cancel writes nothing.

The total is a `TextBlock` in shared column 2, right and center aligned. Overlay creates it with an empty string, and `OverlayNodeInfo` keeps no reference to it. Instance stores it on `InstanceNodeInfo.Total`. `ApplyInstanceFace` sets that text to `ListRowFormat.FormatLength` of `PageListLength` for the instance sections whose `PageId` is this row's page.

The color swatch is a `Button` in shared column 3. The column is 24 px. The button is 14 by 14, margin 0, horizontally and vertically centered, black border thickness 1, `ListRowFormat.PlainButton`, background `ListRowFormat.Swatch`. Overlay `Click` is `OverlayColorClick`. Instance `Click` is `InstanceColorClick`. Both call `ColorDialog.TryPick` in `src/Workbench.Editor/Properties/ColorDialog.cs`. OK stores `#RRGGBB` through the existing apply method. Cancel leaves the color. `ApplyOverlayColor` and `PaintInstanceCluster` write that brush when the color changes.

The visibility button is a `ToggleButton` in shared column 4. The column is 24 px. The button is 16 by 16, margin 0, horizontally and vertically centered, `ListRowFormat.IconToggle`. `AddChildVisible` sets the content through `ListRowFormat.ApplyVisibleFace`: `Lightbulb16.png` when checked, `Lightbulb16_Off.png` when unchecked. `FillOverlayColumns` stores the toggle on `OverlayNodeInfo.VisibleToggle`. `FillInstanceColumns` stores it on `InstanceNodeInfo.VisibleToggle`. `ApplyPageOverlays` sets the overlay toggle's `IsChecked` from `Visible`. `PaintInstanceCluster` sets the instance toggle's `IsChecked` from `Visible`. Overlay `Click` is `OverlayVisibleClick`. Instance `Click` is `InstanceVisibleClick`. The toggle is the rightmost control on the child grid.

## SharedSizeGroups

`Grid.SetIsSharedSizeScope` is set true on the `PageTree` element in `UseChildColumns`. The group names are `ChildIcon`, `ChildTotal`, `ChildColor`, and `ChildVisible`.

| Group | Who participates |
| --- | --- |
| `ChildIcon` | Child shared grid column 0, the badge border |
| `ChildTotal` | Child shared grid column 2, the total text |
| `ChildColor` | Child shared grid column 3, the swatch |
| `ChildVisible` | Child shared grid column 4, the lightbulb toggle |

`ChildIcon`, `ChildTotal`, `ChildColor`, and `ChildVisible` have columns only on overlay and instance rows. `PageFace` has no shared-size group. The page name star column, the child name star column, and folder rows have no group. The summary list has no group.

## Summary list

`ListBox` `PageItems` is declared in `MainWindow.xaml` in the same cell as `PageTreePane`. `ShowLeftPane` shows one of them. `PageItems` has no item template. `ListRowFormat.Fill` in `src/Workbench.Editor/List/ListRowFormat.cs` clears `PageItems.Items` and adds one `ListBoxItem` per instance. The item's `Tag` is the `GeometryInstance`, `HorizontalContentAlignment` is stretch, and `Content` is the grid from `Row`.

`Row` builds a five-column `Grid`: auto, star, auto, 24 px, 24 px. No `SharedSizeGroup`. There is no empty trailing column.

- Column 0. `Image` from `ListRowFormat.Icon("Linear16.png")`, 16 by 16, margin `0,0,4,0`, hit-test invisible.
- Column 1. `TextBlock` from `MainWindow.InstanceFaceName(instance, toolName)`, character ellipsis. The text is `GeometryInstance.Name` when that name is non-empty, and the tool name otherwise.
- Column 2. `TextBlock` of `ListRowFormat.FormatLength(feet)`, right and center aligned. `FormatLength` prints invariant `0.0` plus ` FT`.
- Column 3, 24 px. `Button` swatch, 14 by 14, margin 0, horizontally and vertically centered, black border thickness 1, `ListRowFormat.PlainButton`, background `ListRowFormat.Swatch(instance.Color)`, `Tag` the instance.
- Column 4, 24 px. `ToggleButton`, 16 by 16, margin 0, horizontally and vertically centered, `ListRowFormat.IconToggle`, `IsChecked` from the visible flag, `Tag` the instance. `ApplyVisibleFace` sets `Lightbulb16.png` or `Lightbulb16_Off.png`.

`MainWindow.OnContentRendered` in `src/Workbench.Editor/MainWindow.Summary.cs` wires `PageItems` once: `OnSummaryChromeDown`, `OnSummaryChromeUp`, `OnSummaryOpen`, `OnSummaryProperties`, and `ReloadInstanceLists` on `Activated` and immediately. `OnSummaryOpen` is a double-click on a row. `OnSummaryProperties` is the right-click Properties item. Both call `EditInstanceProperties`, which calls `FormOpener.Show` for the summary instance. Takeoff / Qty is the grand total, `JobLength`. The dialog is the same one a page-tree instance opens, and the page-tree quantity is that page's total. The summary does not open another property dialog. A summary row click calls `SelectInstanceChildren` in `MainWindow.PageTree.Select.cs`. That clears every page-tree mark and selects each instance child whose instance id matches the row. The click does not arm a tool and does not change the active page. The swatch click calls `ShowInstanceColors`, which opens the same `ColorDialog`. The Visible toggle still takes its own click. `ReloadInstanceLists` loads `GeometryStore.LoadJob`, keeps one row per instance id through `PageList`, calls `LoadInstanceToolNames`, and calls `Fill` with `JobLength` (the sum of `section.Length`), `InstanceShown`, and `InstanceToolName`. `Row` passes that tool name to `InstanceFaceName`. A restart reads `GeometryInstance.Name` with the instance, so the page tree and the summary both show the stored name.

`RefreshSummaryVisible` in `MainWindow.PageTree.Instance.Face.cs` sets the existing toggle's `IsChecked`. `PaintSummaryColor` sets the existing swatch's background through `ListRowFormat.Swatch`. Neither method rebuilds the grid.

## Page pane chrome

The left column is `PagePaneColumn`. Its width is 208. The column grid has two rows. Row 0 is the header grid. A horizontal `StackPanel` on the left holds `Button` "Pages" (`PagesPaneClick`) and `Button` "Takeoff Summary" (`TakeoffSummaryPaneClick`). The Pages button has an 8 px right margin. Both use `ListRowFormat.PlainButton`, a transparent background, and no border. A 16 px button on the right uses `Collapse16.png`. The header grid margin is `4,4,4,0`. That button is `PagePaneCollapseClick`. Row 1 is `PagePane`. It holds `PageTreePane` and `PageItems` in one cell. `PageTreePane` holds the toolbar, the search row, and the tree. `PageItems` starts collapsed. That is the Pages view. `PagePane` has no row splitter.

`PagesPaneClick` and `TakeoffSummaryPaneClick` call `ShowLeftPane` in `MainWindow.PageTree.Pane.cs`. That method is the one apply point. It sets `PageTreePane.Visibility` and `PageItems.Visibility`. Pages shows `PageTreePane` and collapses `PageItems`. Takeoff Summary shows `PageItems` and collapses `PageTreePane`. `ShowLeftPane` leaves `PageTree.ItemsSource`, the selected page, and `PageItems.Items` as they are.

`PagePaneCollapseClick` hides `PagePane` and `PagePaneSplitter` and sets `PagePaneColumn` to Auto, which leaves the header. The same button shows them again and restores the column width from before the hide. Collapse leaves the `ShowLeftPane` visibility as it is.

The toolbar is the horizontal `StackPanel` above the tree. Its margin is `4,4,4,0`. Its buttons are 16 px, with an 8 px right margin on every button except the last. Left to right: `New_Folder16.png` (`NewFolderClick`), `Add_Pages16.png` (`AddPagesClick`), `Delete16.png` (`DeletePageClick`), `Properties16.png` (disabled), `Sort16.png` (disabled), `Expand16.png` (`ExpandFoldersClick`), `Collapse16.png` (`CollapseFoldersClick`), `New_Tab16.png` (`NewTabClick`), `New_Window16.png` (`NewWindowClick`). `NewWindowClick` calls `OpenPageInWindow` with the selected node, the same method the page right-click uses.

`Collapse16.png` is `icons/Page Icons/Collapse.png`. The other nine names match that folder: `New_Folder16.png`, `Add_Pages16.png`, `Delete16.png`, `Properties16.png`, `Sort16.png`, `Expand16.png`, `New_Tab16.png`, `New_Window16.png`, and `Cancel16.png`.

The search row is a grid under the toolbar with margin `4,4,4,4`: `TextBlock` "Search:", `TextBox` `PageTreeSearch`, and a button whose image is `Cancel16.png`. `PageTreeSearchChanged` in `src/Workbench.Editor/MainWindow.PageTree.Search.cs` stores the text and calls `ApplyPageTreeQuery`. The cancel button clears the box, which runs that same method with an empty query.

`ApplyPageTreeQuery` sets `PageTreeNode.SearchShown`. A node is shown when the query is empty, when its name contains the query (ordinal, case-insensitive), or when a descendant's name does. `PageTree.ItemContainerStyle` collapses a `TreeViewItem` whose `SearchShown` is false. The header template, the shared-size groups, and the selection handlers are unchanged.

# Page-tree cleanup

Scan of the page-tree files changed since the three compatibility scans. The shared-column grid and the 16px icon faces are the current construction. The sites below still keep a second shape, a dead branch of the previous face, or a second apply of the same effect.

## Summary grid repeats the child columns

`UseChildColumns`, `AddChildTotal`, `AddChildSwatch`, and `AddChildVisible` in `MainWindow.PageTree.OverlaySlot.cs` build the child grid: icon, star name, total, 24px color, 24px visibility, with `ChildIcon`, `ChildTotal`, `ChildColor`, and `ChildVisible`.

`ListRowFormat.Row` builds another five-column grid: `Linear16.png` with a 4px right margin, a star title, a right-aligned length, a 14px swatch, and a 16px lightbulb. The color and visibility columns are `PageFaceGap + PageFaceButton`. That grid has no shared-size group.

The summary grid is a second construction of that column pattern.

## Start/stop icon page falls through to ScalePageId

`ActiveInstancePage` in `MainWindow.PageTree.Instance.cs` returns `LastPage.ShownPage()` when that string is non-empty, and otherwise returns `Sheet.ScalePageId()`. `ArmedOnPage` uses that id. `ApplyInstanceFace` uses `ArmedOnPage` to choose `OnOffRed16.png` or `OnOffGreen16.png`.

`ScalePageId` returns `LastPage.ShownPage()` when that string is non-empty, and otherwise the page id stored at the front of the open place. The `ShownPage` branch in `ActiveInstancePage` repeats that read. The empty branch keeps the place-derived page as the page that colors the start/stop icon.

## Files with no second column or badge builder

`SlotTreeView` reads the item header and draws the drop mark. Page moves are stored from `PageTreeMoving` in `src/Workbench.Editor/MainWindow.PageTree.Move.cs`.

`MainWindow.PageTree.Expand.cs` and `MainWindow.PageTree.TabView.cs` expand and restore folders whose `Kind` is `Folder`.

`SlotTreeView` sets `IsHot` and shows a slot child only when that child has `ShowOnHover`.

`src/Workbench.Editor/Scale/SheetView.Scale.cs` writes `PageScale` and calls `ShowPageVisible` for that page id. `ShowPageVisible` runs `ShowPageScale`.

## Custom tool panel

`CustomToolColumn` is the right column of `WorkbenchBody`, width 208. `CustomToolSplitter` sits between the sheet and that column. `ComboBox` `CustomToolTabs` sits above `CustomToolTree`. The combo lists every Templates sub-tab whose `Exclude` value is not 1. The Defaults tab is not listed. Any other `Exclude` value lists the tab. The Templates ribbon Defaults toggle is the only control that sets Preference `show-defaults-tab`. `ApplyTemplateTabs` shows that sub-tab only when the value is 1. The row cell is the shared template: column 0 is `NodeSlot`, column 1 is `NodeLabel`, column 2 is an empty `NodeCluster`. There is no quantity column.

`ApplyCustomToolTree` in `MainWindow.CustomTools.cs` is the apply point for the tree. `ReloadCustomTools` reads `AppCatalog.ReadTemplateTabs`, fills the combo, and calls `FillTemplateTree`, so the tree has that tab's folders, tools, order, and nesting. It runs when the tree loads and when the ribbon selection leaves Templates. `CustomToolRowReady` and each Templates sub-tab row call `ToolRow`. `ToolRow` fills `NodeSlot` with the start mark, `OnOffGreen16.png`, collapsed, with `ShowOnHover` set, and attaches the Properties context menu. A folder row does not get the mark or the menu. Start and the Linear pick call `CreateToolInstance`. That calls `FormOpener.Show` before any instance is written. The dialog reads Property and keeps Base, Takeoff, and Linear. No code reads or writes ToolBag. The tool name is still passed in the values dictionary. Takeoff / Qty is read-only and shows 0. Confirm writes a new GeometryInstance. Name and Color come from the dialog. `WriteInstance` copies the Base, Takeoff, and Linear Property rows into GeometryBag on that create, then `Sheet.Arm`. An empty name uses the tool name. Cancel writes nothing. The section paint reads that stored Color. There is no stop button on a tool row. Right-click opens the menu that `ToolRow` attached. `EditCustomTool` in `MainWindow.Templates.cs` calls `FormOpener.Show` for that custom bag. A double-click on the row opens the same form. Takeoff / Qty is read-only and shows 0. Confirm calls `SaveCustomTool`, which writes the name on that ToolTemplate when IsDefault is 0, and does not receive a Takeoff value. An empty name keeps the current name. Cancel writes nothing. A default tool offers Properties, and a double-click opens the same form. Both call `FormOpener.Show` for the default bag through `EditDefaultTool`. That form shows the same read-only 0 and does not store Takeoff.

Preference key `custom-tool-tab` stores the last selected tab id. A missing key does not insert a row. On open the combo selects that tab when it still exists.

## Cleanup baseline

Baseline SHA: af5bad229572fed30f790b401a194aaca320214f

This is the 2026-11-13 master cleanup plan. The list is every src/ file whose committed content differs between that SHA and 3d31493db0604c22cdc915dc55a2430759fa2993. The line count is the current file. A deleted file shows the line count of the removed file.

- src/Workbench.Data/AppCatalog.Categories.cs: 647
- src/Workbench.Data/AppCatalog.ComposeDefaults.cs: 235
- src/Workbench.Data/AppCatalog.CopyLinear.cs: 63
- src/Workbench.Data/AppCatalog.Items.cs: 5
- src/Workbench.Data/AppCatalog.Keys.cs: 57
- src/Workbench.Data/AppCatalog.Layers.cs: 380
- src/Workbench.Data/AppCatalog.Open.cs: 124
- src/Workbench.Data/AppCatalog.Project.cs: 29
- src/Workbench.Data/AppCatalog.Scaffold.cs: 474
- src/Workbench.Data/AppCatalog.Tools.cs: 31
- src/Workbench.Data/AppCatalog.cs: 388
- src/Workbench.Data/AppPreference.cs: 124
- src/Workbench.Data/Assembly.Write.cs: 5
- src/Workbench.Data/GeometryStore.EnsureInstancePage.cs: 24
- src/Workbench.Data/GeometryStore.EnsureSchema.cs: 205
- src/Workbench.Data/GeometryStore.Visibility.cs: 137
- src/Workbench.Data/GeometryStore.WriteInstance.cs: 80
- src/Workbench.Data/Ingest.BlankPage.cs: 130
- src/Workbench.Data/Ingest.WriteTiff.cs: 331
- src/Workbench.Data/Item.Write.cs: 5
- src/Workbench.Data/JobFolder.Ensure.cs: 77
- src/Workbench.Data/JobSqlite.cs: 63
- src/Workbench.Data/JobStore.Open.cs: 407
- src/Workbench.Data/JobStore.State.cs: 36
- src/Workbench.Data/JobStore.WriteBag.cs: 122
- src/Workbench.Data/OpenTab.cs: 134
- src/Workbench.Data/PageGroup.Move.cs: 338
- src/Workbench.Data/PageOverlay.cs: 469
- src/Workbench.Data/PageStore.Delete.cs: 141
- src/Workbench.Data/PageStore.Level.cs: 97
- src/Workbench.Data/PageStore.Rename.cs: 380
- src/Workbench.Data/PageStore.Scale.cs: 93
- src/Workbench.Editor/Catalog/AddProperty.cs: 5
- src/Workbench.Editor/Catalog/CopyTool.cs: 5
- src/Workbench.Editor/Catalog/SaveDefaultTool.cs: 69
- src/Workbench.Editor/Job/PageWindow.xaml.cs: 155
- src/Workbench.Editor/List/ListOpenSheet.cs: 217 deleted
- src/Workbench.Editor/MainWindow.CustomTools.cs: 271
- src/Workbench.Editor/MainWindow.PageTree.Instance.Face.cs: 379
- src/Workbench.Editor/MainWindow.PageTree.Instance.Properties.cs: 134
- src/Workbench.Editor/MainWindow.PageTree.Menu.cs: 138
- src/Workbench.Editor/MainWindow.PageTree.Open.cs: 74
- src/Workbench.Editor/MainWindow.PageTree.Overlay.cs: 463
- src/Workbench.Editor/MainWindow.PageTree.Select.cs: 301
- src/Workbench.Editor/MainWindow.PageTree.cs: 81
- src/Workbench.Editor/MainWindow.Properties.cs: 659
- src/Workbench.Editor/MainWindow.Summary.cs: 183
- src/Workbench.Editor/MainWindow.Tabs.Load.cs: 183
- src/Workbench.Editor/MainWindow.Tabs.New.cs: 39
- src/Workbench.Editor/MainWindow.Tabs.cs: 447
- src/Workbench.Editor/MainWindow.Templates.cs: 764
- src/Workbench.Editor/MainWindow.xaml: 492
- src/Workbench.Editor/Page/Legend.Drag.cs: 66
- src/Workbench.Editor/Page/Legend.Rows.cs: 104
- src/Workbench.Editor/Page/Legend.cs: 338
- src/Workbench.Editor/Page/PageFitPan.cs: 243
- src/Workbench.Editor/Page/RenamePages.cs: 206
- src/Workbench.Editor/Paint/SheetView.PaintDraft.cs: 195
- src/Workbench.Editor/Paint/SheetView.PaintHover.cs: 118
- src/Workbench.Editor/Paint/SheetView.PaintSections.cs: 383
- src/Workbench.Editor/Properties/AdvancedTree.Columns.cs: 401
- src/Workbench.Editor/Properties/AdvancedTree.Toolbar.cs: 116
- src/Workbench.Editor/Properties/AdvancedTree.xaml: 30
- src/Workbench.Editor/Properties/AdvancedTree.xaml.cs: 520
- src/Workbench.Editor/Properties/AdvancedView.xaml: 140 deleted
- src/Workbench.Editor/Properties/AdvancedView.xaml.cs: 1062 deleted
- src/Workbench.Editor/Properties/ColorDialog.cs: 53
- src/Workbench.Editor/Properties/DeveloperView.Compose.cs: 13
- src/Workbench.Editor/Properties/DeveloperView.Grid.cs: 444
- src/Workbench.Editor/Properties/DeveloperView.Import.cs: 264
- src/Workbench.Editor/Properties/DeveloperView.xaml: 77
- src/Workbench.Editor/Properties/DeveloperView.xaml.cs: 61
- src/Workbench.Editor/Properties/FormBuilderView.xaml: 64
- src/Workbench.Editor/Properties/FormBuilderView.xaml.cs: 473
- src/Workbench.Editor/Properties/FormDialog.xaml: 24
- src/Workbench.Editor/Properties/FormDialog.xaml.cs: 321
- src/Workbench.Editor/Properties/FormFields.cs: 1530
- src/Workbench.Editor/Properties/FormOpener.cs: 142
- src/Workbench.Editor/Properties/FormulaEditor.xaml: 41
- src/Workbench.Editor/Properties/FormulaEditor.xaml.cs: 72
- src/Workbench.Editor/Properties/FormulaEvaluator.cs: 884
- src/Workbench.Editor/Properties/InstancePrimitives.cs: 34
- src/Workbench.Editor/Select/SheetView.GeometryContext.cs: 181
- src/Workbench.Editor/Select/SheetView.GeometryEdgeContext.cs: 148
- src/Workbench.Editor/Select/SheetView.GeometryPointEdit.cs: 179
- src/Workbench.Editor/Select/SheetView.GeometryPointInsert.cs: 376
- src/Workbench.Editor/Select/SheetView.GeometrySectionMove.cs: 152
- src/Workbench.Editor/Select/SheetView.GeometryVertexDrag.cs: 407
- src/Workbench.Editor/Settings/SettingsView.xaml: 9
- src/Workbench.Editor/Settings/SettingsView.xaml.cs: 58
- src/Workbench.Editor/Tool/MainWindow.ToolPick.cs: 217
- src/Workbench.Editor/Workbench.Editor.csproj: 53

Over 1500 lines: src/Workbench.Editor/Properties/FormFields.cs has 1530 lines.

## Property path scan

A Linear form and a new Linear instance read the catalog `Property` table. Neither path writes `Property`. `AppCatalog.Open` calls `EnsureProperty`, which runs `CREATE TABLE IF NOT EXISTS Property` and inserts no rows.

### Methods that read or write Property for a form or an instance

- `AppCatalog.ReadLinearProperties` reads. It loops the fixed names `Base`, then `Takeoff`, then `Linear`, and calls `ReadStored` once per name. There is no `Input`, `FormPlacement`, `Locked`, or empty-key filter in this method.
- `AppCatalog.ReadStored` is the private query. With a layer it runs `SELECT Key, Label, Layer, ValueType, Formula, Input, InputCondition, Units, OrderIndex, FormPlacement, Locked FROM Property WHERE Layer = @Layer ORDER BY OrderIndex, Label`. The bound value is that one layer string. With a null layer the same select has no `WHERE`. `ReadLinearProperties` always passes a layer, so this path uses the `WHERE`.
- `FormDialog.ReadShown` reads by calling `ReadLinearProperties`. It drops a null row and a row whose `Key` is empty. When `_kind` is `DefaultTool` or `CustomTool` it keeps every remaining row, and when `_values` does not already contain that key it sets `_values[key]` to `Formula`, or to `""` when `Formula` is null. When `_kind` is anything else, including `NewInstance` and `ExistingInstance`, it drops `Input == 0` and does not copy `Formula` into `_values`. `InvalidOperationException`, `IOException`, `ArgumentException`, and `DbException` leave the shown list empty. It does not read `ShowsOnForm`, `FormPlacement`, or the keys passed into the dialog.
- `GeometryStore.WriteInstance` reads `Property` only when `GeometryInstance` has no row for that id. It clears `instance.Bag.Values`, then for each `ReadLinearProperties` row with a non-empty `Key` sets the bag and inserts `GeometryBag` with `Value` equal to `Formula`, or `""` when `Formula` is null. That read uses the same three-layer filter and does not apply the `Input == 0` skip. When the instance row already exists, `WriteInstance` does not read `Property`. It updates `Name` and `Color` and upserts the bag it was given.

No method on the open-form path or the new-instance path inserts, updates, or deletes `Property`.

### Open Linear form

The rows on the dialog are the `ReadShown` list, placed by `FormDialog.Arrange` and `FormFields.Place`. `Place` positions every slot it is given. The `PropertyKey` list passed into `FormOpener.Show` is kept on the dialog and is not the list that is drawn.

Each opener loads `AppCatalog.LoadScaffoldingProperties` from `PropertyKey` and builds a value dictionary before the dialog. `ReadShown` leaves a value in place when the key is already in that dictionary, so `Formula` is copied only for a `Property.Key` that the opener did not already put there.

- Templates ribbon button Linear calls `MainWindow.TemplatesLinearClick`. That loads every `PropertyKey`, fills each one from `LoadScaffoldBag` (the five seed keys, each `Value` `""`, and `""` for every other `PropertyKey`), orders that list with `FormOrder`, and calls `FormOpener.Show` with `FormOpen.DefaultTool`. `FormOpener.Kind` maps that to `FormBagKind.DefaultTool`. `ReadShown` therefore keeps `Input == 0` rows. Confirm calls `AppCatalog.CopyLinear`, which reads `Name` from the dictionary and inserts `ToolTemplate`. It does not read or write `Property`.
- Properties on a default Linear tool calls `EditDefaultTool`, then `ShowToolForm(tool, FormOpen.DefaultTool)`. `ReadFormText` ignores the tool id and sets `Name`, `Color`, `Takeoff`, `IncludeOnProposal`, and `IsAlternate` to `""`. `ShowToolForm` then puts every `PropertyKey` into the dictionary from that text, and replaces `Name` with the tool name when the trimmed name is not empty. The same `DefaultTool` `ReadShown` path runs. Confirm calls `SaveToolBag`, which updates `ToolTemplate.Name` and does not write `Property`. Callers are `OpenTemplateTool` on the defaults tab, `TemplateToolRowReady` when `IsDefault != 0`, and `CustomToolOpen` when `IsDefault != 0`.
- Properties on a custom Linear tool calls `EditCustomTool`, then `ShowToolForm(tool, FormOpen.CustomTool)`. The dictionary is built the same way. `FormBagKind.CustomTool` uses the same keep-all `ReadShown` rule as `DefaultTool`. Confirm calls `SaveCustomTool`, which updates `ToolTemplate.Name` and does not write `Property`. Callers are `OpenTemplateTool` off the defaults tab, `TemplateToolRowReady` when `IsDefault == 0`, `CustomToolOpen` when `IsDefault == 0`, and the custom-tool row properties action.

`FormOpener.Show` calls `EnsureFormLayout` first. That reads the `form-layout` preference. `ReadShown` does not use it.

A row whose `Key` is `Takeoff` is drawn by `EditorFor` as the quantity string. `FormOpener.Quantity` returns `"0"` for `DefaultTool`, `CustomTool`, and `NewInstance`.

The Advanced button calls `FormDialog.AdvancedClick`, then `MainWindow.OpenAdvanced`. `AdvancedTree.Reload` ignores the form keys and the form bag. Returning from Advanced through `LeaveProperties` does not call `ApplySurface`. Returning from Form Builder calls `ApplySurface`, which calls `ReadShown` again.

### Create new Linear instance

Both entries build a new `GeometryInstance` with a new id, copy the dialog dictionary into `Bag.Values`, remove `Takeoff`, and call `GeometryStore.WriteInstance`. Because the id is new, `WriteInstance` clears that bag and replaces it with one `GeometryBag` row per `ReadLinearProperties` row. The stored value is `Formula`. Text typed on the form is not what is stored. `Input == 0` rows are stored even when the dialog hid them.

- A template row or a custom-tool row activate calls `StartCustomTool`, then `CreateToolInstance(tool, FormBagKind.NewInstance)`, after `PageHasScale`. The dictionary is `ReadFormText` (the five seed keys at `""`) plus `Name` set to the tool name when that name is not empty. `FormOpen.NewInstance` makes `ReadShown` drop `Input == 0` and skip the `Formula` copy. A kept row shows the dictionary text when the key is present, and `""` when it is not. `EditorFor` still shows `"0"` when the key is `Takeoff`.
- Home ribbon button Linear calls `LinearToolClick`. When a tool is already armed it reveals the property tabs and does not open a form. Otherwise it calls `ToolPick`, `LinearToolList.Load` (`ToolTemplate` where `Kind` is Linear), and `LinearToolPick`. The chosen default tool uses `FormBagKind.DefaultTool`. A custom tool uses `FormBagKind.CustomTool`. The dictionary starts as the same five seed keys, with `Name` set from the tool name when that name is not empty. `ReadShown` therefore keeps `Input == 0` rows and copies `Formula` into any `Property.Key` that is not already in the dictionary. `WriteInstance` still replaces the bag with `Formula` for every Base, Takeoff, and Linear row.

An existing instance form uses the same `ReadShown` instance filter. `EditInstanceProperties` is called for `FormOpen.PageInstance` and `FormOpen.SummaryInstance`. Its save calls `WriteInstance` on an id that already exists, so that save does not read `Property`.

### Paths that can return a Layer other than Base, Takeoff, or Linear

`ReadLinearProperties` cannot. These methods can.

- `AppCatalog.ReadProperties` calls `ReadStored` with a null layer. The select has no `WHERE`. It returns every `Property` row. Callers are `AdvancedTree.ReadFormulas`, `AdvancedTree.Columns.FindLabel`, and `AdvancedTree.Columns.Store`.
- `AppCatalog.ReadPropertyLayers` runs `SELECT Layer FROM Property GROUP BY Layer ORDER BY Layer`. There is no layer filter. Callers are `AdvancedTree.Load` and `DeveloperView.ReadLayers`.
- `AppCatalog.ReadPropertyRows` returns an empty list when the layer string is empty. Otherwise it calls `ReadStored` with `WHERE Layer = @Layer` for whatever string the caller passed. `AdvancedTree.Load` passes each name from `ReadPropertyLayers`. `DeveloperView.ReadRows` passes the selected layer.
- `AppCatalog.AddPropertyRow` inserts `Layer` as the caller string, with `Input` 0, empty `Formula`, `OrderIndex` 0, and `Locked` 0. `AdvancedTree.AddPropertyClick` passes `ChosenCategory`, which is the selected category, the selected property's category, or `Takeoff Data` when nothing matching is selected. `DeveloperView.AddLayerPropertyClick` passes the selected layer. `Takeoff Data`, `Area`, `Count`, `Assembly`, `Item`, and `Job` are outside Base, Takeoff, and Linear. The next `ReadProperties` or `ReadPropertyRows` call returns that row. `ReadLinearProperties` does not.
- `AppCatalog.ImportPropertyRows` inserts or, on a `Label` conflict, updates `Layer` from the caller pair. `DeveloperView.LayerOf` maps scan folders to `Base`, `Takeoff`, `Linear`, `Area`, `Count`, `Assembly`, `Item`, and `Job`.
- `AppCatalog.WritePropertyRow` updates by `WHERE Key = @Key AND (@Renamed = 0 OR Locked = 0)`. It does not change `Layer` and does not filter `Layer`. The label-taken read is `WHERE Label = @Label AND Key <> @Key`.
- `AppCatalog.WritePropertyLayerLock` runs `UPDATE Property SET Locked = @Locked WHERE Layer = @Layer` for the caller string, including a layer outside the three names.
- `AppCatalog.RewritePropertyLabel` reads `SELECT Key, Formula FROM Property` with no `WHERE`, then updates `Formula` by `Key` on every row whose formula text changes.
- `AppCatalog.DeletePropertyRow` runs `DELETE FROM Property WHERE Key = @Key AND Locked = 0`. There is no layer filter.
- `AppCatalog.AddPropertyRow` also reads `SELECT Label FROM Property` with no `WHERE` before the insert.

`AdvancedTree.Load` is reachable while a Linear form is open, because the Advanced button calls `OpenAdvanced` and `Reload` then `Load`. That grid is filled from `ReadPropertyLayers` and `ReadPropertyRows`. Those rows are not passed into `ReadShown`.

## Packet

- Scan the live property-management path and report exactly how a Linear form and a new Linear instance receive their properties.
- Files: .ai/HANDOFF.md, .ai/STATUS.md
- Deviation: none
