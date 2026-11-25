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

`ApplyCustomToolTree` in `MainWindow.CustomTools.cs` is the apply point for the tree. `ReloadCustomTools` reads `AppCatalog.ReadTemplateTabs`, fills the combo, and calls `FillTemplateTree`, so the tree has that tab's folders, tools, order, and nesting. It runs when the tree loads and when the ribbon selection leaves Templates. `CustomToolRowReady` and each Templates sub-tab row call `ToolRow`. `ToolRow` fills `NodeSlot` with the start mark, `OnOffGreen16.png`, collapsed, with `ShowOnHover` set, and attaches the Properties context menu. A folder row does not get the mark or the menu. Start and the Linear pick call `CreateToolInstance`. That calls `FormOpener.Show` before any instance is written. The dialog reads DefaultProperty. A custom tool's rows are ToolBag. The tool name is still passed in the values dictionary. Takeoff / Qty is read-only and shows 0. Confirm writes a new GeometryInstance. Name and Color come from the dialog. `WriteInstance` clears any passed bag and copies DefaultProperty when the tool is the default, or that tool's ToolBag when the tool is custom. PropertyKey is the label. Value is the formula, or empty. An existing instance updates only its own GeometryBag. A later edit of the tool bag does not change that instance. Then `Sheet.Arm`. An empty name uses the tool name. Cancel writes nothing. The section paint reads that stored Color. There is no stop button on a tool row. Right-click opens the menu that `ToolRow` attached. `EditCustomTool` in `MainWindow.Templates.cs` calls `FormOpener.Show` for that custom bag. A double-click on the row opens the same form. Takeoff / Qty is read-only and shows 0. Confirm calls `SaveCustomTool`, which writes the name on that ToolTemplate when IsDefault is 0, and does not receive a Takeoff value. An empty name keeps the current name. Cancel writes nothing. A default tool offers Properties, and a double-click opens the same form. Both call `FormOpener.Show` for the default bag through `EditDefaultTool`. That form shows the same read-only 0 and does not store Takeoff.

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
- src/Workbench.Data/GeometryStore.WriteInstance.cs: 278
- src/Workbench.Data/Ingest.BlankPage.cs: 130
- src/Workbench.Data/Ingest.WriteTiff.cs: 331
- src/Workbench.Data/Item.Write.cs: 5
- src/Workbench.Data/JobFolder.Ensure.cs: 100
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
- src/Workbench.Editor/Properties/FormulaEvaluator.cs: 889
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

A Linear form reads `DefaultProperty`. A new instance reads `DefaultProperty` when its tool is the default and `ToolBag` when its tool is custom. `Group` and `Label` are the primary key. `AppCatalog.Open` calls `EnsureProperty`, which creates `DefaultProperty` when it is missing. A table without `Group` or `AdvancedGroup` is dropped. A `ToolBag` without `AdvancedGroup` is dropped. When the table has no rows, and when import runs, the rows are replaced from `artifacts/default-properties.csv`, including `AdvancedGroup`. Each seeded row stores the AdvancedGroup from that CSV. Item is only Name, Description, Item #, and Default Properties View. Catalog open writes a changed AdvancedGroup onto every matching label and cascades that row to every ToolBag. `!LinearTotal`, `!PointCount`, and `!SegmentCount` are hardcoded. They start in group `_Takeoff Item`, AdvancedGroup Takeoff Data, and OrderIndex 25, 26, and 27. A saved Group, AdvancedGroup, and OrderIndex are stored in `PrimitiveDisplay` and read back on the next open. The takeoff engine hardcodes those three labels and does not read them from `DefaultProperty`. The Developer grid shows those three rows. Dragging one row onto another row in the same group reorders that group and writes OrderIndex. A drop on a row in a different group does nothing. Their values are not stored. Add opens a dialog that asks for the name and the group. Import replaces every `DefaultProperty` row with that CSV and keeps each row's group.

- `AppCatalog.ReadDefaultProperties` reads every `DefaultProperty` row ordered by group, then `OrderIndex`, then `Label`. The default-tool form reads it. `ReadToolProperties` reads the `DefaultProperty` rows in the groups for `ToolTemplate.Kind` when the tool is not custom, and `ToolBag` when it is. A custom-tool form reads and writes that tool's `ToolBag`. A new-instance form reads `ReadToolProperties` for the tool id it was given. An existing-instance form and the Advanced tab read and write that instance's `GeometryBag` directly. The three primitives are displayed live from `InstancePrimitives.Value` and are never stored. The Developer tab is always available. It loads `ReadDefaultProperties` and groups the rows by `Group`. The grid always shows hardcoded `!LinearTotal`, `!PointCount`, and `!SegmentCount` rows and does not take those keys from `DefaultProperty`. Their Group, AdvancedGroup, and OrderIndex are read from `PrimitiveDisplay` when a row is stored, and the starting values are used when it is not. Dragging a row onto another row in the same group reorders that group and writes each OrderIndex. A drop on a row in a different group does nothing. Group and AdvancedGroup on a primitive can be edited and are written to `PrimitiveDisplay`. A primitive cannot be deleted or renamed. Its value is not written to `DefaultProperty` or `GeometryBag`. The column after Group is AdvancedGroup, an editable dropdown of the names on those rows. A chosen or typed name is stored by `WritePropertyRow`. The CSV seed inserts AdvancedGroup. There is no layer list. The label of a system row is not renamed. Add, delete, rename, and lock save to `DefaultProperty`. Confirming that dialog creates the row with the entered name and the selected group. Canceling creates nothing. A Developer change cascades to ToolBags only. Existing instances are not updated and go stale. A new instance copies the current bag at create time. That add inserts the new label into every `ToolBag` whose tool has IsDefault 0 and whose Kind receives the group. The row is still there after the catalog is opened again. The Locked column writes that row's Locked flag. Import replaces the rows from `artifacts/default-properties.csv`, keeps each group, and reloads the grid.
- `FormDialog.ReadShown` uses `Label` as the key. Default, custom, and new-instance forms show every row of the selected bag. Formula text fills the field unless the label is Name or Color and the caller already set that column. An existing instance reads each `GeometryBag` key from that table and uses the stored value. `!LinearTotal`, `!PointCount`, and `!SegmentCount` are shown from `InstancePrimitives.Value` and are not written back.
- `GeometryStore.WriteInstance` copies rows only when `GeometryInstance` has no row for that id. It clears any passed bag. A default tool inserts one `GeometryBag` row for each `DefaultProperty` label in the groups for `Type`. `!LinearTotal`, `!PointCount`, and `!SegmentCount` are not copied into `GeometryBag`. An existing instance save through `WriteInstance` skips those keys. The Advanced tab and the Form for an existing instance read and write `GeometryBag` directly and skip any key that starts with `!`. The three primitives are displayed live from `InstancePrimitives.Value` and are never stored. A custom tool inserts one row for each label in that tool's `ToolBag`. PropertyKey is the label. The value is `Formula`, or empty. Linear uses `_Item`, `_Takeoff Item`, `_Line`, and `_Linear`. Area uses `_Item`, `_Takeoff Item`, and `_Area`. Count uses `_Item`, `_Takeoff Item`, and `_Count`. Segment uses `_Item`, `_Takeoff Item`, `_Line`, and `_Segment`. Assembly uses `_Item` and `_Assembly`. Part uses `_Item` and `_Part`. Job uses `_Job`. Item uses `_Item`. `CopyLinear` copies the groups for the tool's Kind into the new tool's `ToolBag`. A new linear instance stores Type `Linear`. Formula text names labels. An existing instance updates only its own `GeometryBag` and does not re-read the tool. `FormulaEvaluator` resolves a property name by that label through the supplied lookup. A user-mode custom-tool rename rewrites formula text only in that ToolBag. `RenameInstanceLabel` rewrites formula text only in that instance's GeometryBag. A Developer change cascades to ToolBags only. Existing instances are not updated and go stale. A new instance copies the current bag at create time. A DefaultProperty add inserts the new label into every ToolBag whose tool has IsDefault 0 and whose Kind receives the group. A rename, delete, or value change is written to every ToolBag that contains the label. A rename writes the new label and rewrites formula text in DefaultProperty and every ToolBag. A delete removes that label from every ToolBag. A value change writes that row's formula onto each ToolBag that has the label. The Developer tab is always available. `DeveloperView` reads and writes `DefaultProperty`. It reads and writes `PrimitiveDisplay` for the three primitive display fields only.

## Packet

- Correct the AdvancedGroup values in the Developer grid. Item group contains only Name, Description, Item #, and Default Properties View. All other default properties receive the AdvancedGroup from the approved PlanSwift scan list. Write the values into live DefaultProperty rows and cascade the AdvancedGroup to every ToolBag.
- Files: artifacts/default-properties.csv, src/Workbench.Data/AppCatalog.Property.cs, src/Workbench.Data/AppCatalog.DeveloperPush.cs, .ai/STATUS.md, .ai/HANDOFF.md, files.csv
- Deviation: none
