# Page-tree construction

One `HierarchicalDataTemplate` on `PageTree` in `src/Workbench.Editor/MainWindow.xaml` is the header for every node. Kind-specific chrome is added after `NodeRow` loads. `OverlayRowLoaded` and `OverlayRowContext` in `src/Workbench.Editor/MainWindow.PageTree.Overlay.cs` both call `ApplyPageTreeRow`. That method runs `PinPageTreeRow`, then `WatchNodeSlot`, then `PlacePageVisible`.

## ItemTemplate

`NodeRow` is a `Border`. Its child is an unnamed `Grid` with three columns.

- Column 0, width 0. `Canvas` `NodeSlot`, width 19, height 0, left and top aligned, transparent background, `IsHitTestVisible` false, `ClipToBounds` false. The template leaves it empty.
- Column 1, star. An unnamed `Grid` with no column definitions. It holds `TextBlock` `NodeLabel` (`Text` bound to `Name`, character ellipsis, no wrap) and `TextBox` `NodeEdit` (`Text` bound to `EditText`, `Visibility` collapsed, `IsVisibleChanged` `PageTreeEditVisible`, `PreviewKeyDown` `PageTreeEditKeyDown`). The two overlap in the same cell.
- Column 2, auto. `Grid` `NodeCluster`, right and center aligned. Its only child is horizontal `StackPanel` `NodeRight`, right and center aligned. The template leaves `NodeRight` empty.

Triggers on the template:

- `IsEditing` true collapses `NodeLabel` and shows `NodeEdit`.
- `PageTreeHover.IsHot` on `NodeRow` sets the row background to `SystemColors.InactiveSelectionHighlightBrush` and the label foreground to `SystemColors.InactiveSelectionHighlightTextBrush`.
- `IsSelected` true sets the row background to `SystemColors.HighlightBrush` and the label foreground to `SystemColors.HighlightTextBrush`.

`PageTree.Resources` replaces the highlight and inactive-selection brushes with transparent, and both highlight text brushes with `SystemColors.ControlTextColor`.

The template declares no `SharedSizeGroup`. `PageTree.ItemContainerStyle` collapses a `TreeViewItem` when `SearchShown` is false. It does not change the header.

## Sites that change a TreeViewItem after the template is applied

`PinPageTreeRow` in `src/Workbench.Editor/MainWindow.PageTree.OverlaySlot.cs` walks from `NodeRow` to its `TreeViewItem`. On each `Border` named `Bd` it sets `Grid.ColumnSpan` to 2. On each `ContentPresenter` it sets `HorizontalAlignment` to stretch. On the item's first visual child, when that child is a `Grid` with at least three columns, it sets column 1 to star and column 2 to 0. When that grid has two columns, it sets column 1 to star. It adds nothing and removes nothing.

`WatchNodeSlot` in the same file calls `EnsureInstanceTree`, then `FillTreeRow`. The first time it sees a row it stores the row, subscribes `LayoutUpdated` and `Unloaded`, and calls `AlignNodeSlot`. A later pass calls `AlignNodeSlot` again and, when that returns true, `ShowSlotButton`.

`AlignNodeSlot` finds `NodeSlot` and the row's `TreeViewItem`. The anchor is that item's parent `TreeViewItem`, or the item itself when it has no parent item. `TryExpanderColumn` reads the template part named `Expander` and takes column 0 of that expander's parent grid. The slot width becomes that column's `ActualWidth`, the slot height becomes the row height, and the slot's left margin becomes the expander column's X in the row's coordinates. `Tag` becomes that width. `FitSlotButton`, when the slot has one child, sets that child to 16 by 16, `Canvas.Left` 0, and `Canvas.Top` so the 16-pixel child is centered in the slot. These methods add nothing and remove nothing.

`FillTreeRow` returns unless the node kind is overlay or instance and the five-column grid is absent. `FillOverlayColumns` and `FillInstanceColumns` then build the child row. `UseChildColumns` removes the name `Grid` and `NodeCluster` from the template host and adds the five-column grid described below. `AddChildTotal`, `AddChildSwatch`, and `AddChildVisible` add the total, swatch, and visibility toggle. The visibility toggle is the rightmost control. The overlay path adds one `Button` to `NodeSlot`. The instance path adds one `Image` to `NodeSlot`.

`PlacePageVisible` in `src/Workbench.Editor/MainWindow.PageTree.cs` returns unless the kind is page, the node is not a folder, and `Id` is non-empty. `EnsurePageSheet` adds two column definitions and the `PageSheet` image to the name grid. `EnsurePageFace` adds `Grid` `PageFace` to `NodeRight`. `EnsurePageMarkup` adds `ToggleButton` `PageMarkup` to `PageFace`. `EnsurePageVisible` adds `ToggleButton` `PageVisible` to `PageFace`. `EnsurePageScale` adds `Image` `PageScale` to `PageFace`. Each `Ensure*` returns the existing named element on a later pass, so the second pass adds nothing.

`ShowPageVisible`, `ShowPageMarkup`, `ShowPageScale`, and `ApplyPageFace` change checked state, icon content, and visibility. `ShowSlotButton` and `ShowOverlayScale` change the overlay slot button's visibility and the slot's `IsHitTestVisible`. `ApplyInstanceFace` and `PaintInstanceCluster` change the instance name, total text, swatch brush, visibility checked state, and start-stop icon. Those methods add nothing and remove nothing.

`MainWindow.PageTree.Drag.cs`, `MainWindow.PageTree.DragMark.cs`, `MainWindow.PageTree.Edit.cs`, `MainWindow.PageTree.Expand.cs`, `MainWindow.PageTree.Select.cs`, `MainWindow.PageTree.TabView.cs`, and `MainWindow.PageTree.Menu.cs` read `TreeViewItem` containers or set `IsExpanded`. They do not add or remove header elements. `MainWindow.PageTree.OverlayHover.cs` sets `PageTreeHover.IsHot` and calls `ShowSlotButton`. It adds nothing and removes nothing.

Folder rows receive `PinPageTreeRow` and an empty aligned `NodeSlot`. `FillTreeRow` and `PlacePageVisible` both return, so the header stays the template.

## Page row

`PlacePageVisible` runs after `FillTreeRow`. For a page, `FillTreeRow` returns, so `NodeCluster` and `NodeRight` stay in template column 2, and `NodeSlot` stays empty.

The page badge is `Image` `PageSheet`, source `PageSheet16.png` from `ListRowFormat.Icon`, in column 0 of the name grid (the template's column-1 grid, parent of `NodeLabel`). Its margin is `0,0,4,0`. `EnsurePageSheet` gives that grid an auto column and a star column, moves `NodeLabel` and `NodeEdit` to the star column, and puts `PageSheet` in the auto column.

The name is `NodeLabel` in that star column. `NodeEdit` stays in the same cell and is shown when `IsEditing` is true.

The markup button, visibility button, and scaled badge are children of `Grid` `PageFace`, the only child of `NodeRight`. `PageFace` has three columns.

- Column 0, pixel width `PageFaceGap + PageFaceButton` (24). `ToggleButton` `PageMarkup`, 16 by 16, margin 0, `ListRowFormat.IconToggle`, column 0, horizontally and vertically centered. The 16 px button is centered in the column. `ShowPageMarkup` sets its content to `Markup16.png` when checked and `Markup16_Off.png` when unchecked, then sets `Visibility` to collapsed. `PageMarkupClick` sets `IsChecked` false and calls `ShowPageMarkup`. The column keeps its width while the button is collapsed.
- Column 1, pixel width `PageFaceGap + PageFaceButton` (24), no shared-size group. `ToggleButton` `PageVisible`, 16 by 16, margin 0, `ListRowFormat.IconToggle`, column 1, horizontally and vertically centered. The 16 px button is centered in the column. `IconToggle` centers its `ContentPresenter`. `ShowPageVisible` checks it when `PageChildrenShown` is true, sets the content to `Page_Visibility16.png` when checked and `Converted16_Off.png` when unchecked, and sets `Visibility` to visible when `page.Children.Count > 0` and collapsed otherwise.
- Column 2, pixel width `PageFaceGap + PageFaceButton` (24), no shared-size group. `Image` `PageScale`, source `Scaled16.png`, 16 by 16, margin 0, horizontally and vertically centered, column 2. `ShowPageScale` sets `Visibility` to visible when `PageStore.TryScale` returns true for the page id, and collapsed otherwise. The column keeps its width while the image is collapsed.

`NodeSlot` on a page row has no child. `AlignNodeSlot` still sizes it to the anchor expander column.

## Child row

Overlay and instance rows take the same column rebuild. `UseChildColumns` removes the name grid and `NodeCluster` (and with it `NodeRight`) from the template host. It adds a new `Grid` in host column 1 with five columns: auto `ChildIcon`, star with no group, auto `ChildTotal`, 24 px `ChildColor`, and 24 px `ChildVisible`. The visibility toggle is the rightmost control. There is no empty trailing column. Host column 0 still holds `NodeSlot`. Host column 2 is empty after `NodeCluster` is removed.

The indent-slot control is the single child of `Canvas` `NodeSlot`. `AlignNodeSlot` places that canvas on the parent `TreeViewItem`'s expander column (the row's own expander column when the row is a root).

- Overlay: a `Button`, 16 by 16, `ListRowFormat.PlainButton`, content `ListRowFormat.Icon("ScaledPage16.png")`, `Tag` the node, `Click` `OverlayScaleRowClick`. It is created collapsed. `ShowOverlayScale` sets it visible when the node is selected or `PageTreeHover.IsHot` is true, and then sets the slot `IsHitTestVisible` to that same flag. The slot `Tag` must already be a double, which `AlignNodeSlot` writes.
- Instance: an `Image` from `ListRowFormat.Icon("OnOffGreen16.png")`, `Tag` the node, hit-test visible, `PreviewMouseLeftButtonDown` `OnInstanceStartStopClick`. `FillInstanceColumns` sets the slot `IsHitTestVisible` true. `ApplyInstanceFace` switches the source to `OnOffRed16.png` when `ArmedOnPage` is true, and back to `OnOffGreen16.png` otherwise.

The badge is a `Border` in shared column 0, hit-test invisible, margin `0,0,4,0`, holding one image. Overlay uses `Overlay16.png`. Instance uses `Linear16.png`.

The name is `NodeLabel` in the original name grid, which `UseChildColumns` reparents into shared column 1. `NodeEdit` stays in that same grid. `PlacePageVisible` returns for these kinds, so `PageSheet` is not added.

The total is a `TextBlock` in shared column 2, right and center aligned. Overlay creates it with an empty string, and `OverlayNodeInfo` keeps no reference to it. Instance stores it on `InstanceNodeInfo.Total`. `ApplyInstanceFace` sets that text to `ListRowFormat.FormatLength` of `PageListLength` for the instance sections whose `PageId` is this row's page.

The color swatch is a `Button` in shared column 3. The column is 24 px. The button is 14 by 14, margin 0, horizontally and vertically centered, black border thickness 1, `ListRowFormat.PlainButton`, background `OverlaySwatchBrush`. Overlay `Click` is `OverlayColorClick`. Instance `Click` is `InstanceColorClick`. `PaintInstanceCluster` writes a new brush when the instance color changes.

The visibility button is a `ToggleButton` in shared column 4. The column is 24 px. The button is 16 by 16, margin 0, horizontally and vertically centered, `ListRowFormat.IconToggle`. `AddChildVisible` sets the content through `ListRowFormat.ApplyVisibleFace`: `Lightbulb16.png` when checked, `Lightbulb16_Off.png` when unchecked. Overlay `Click` is `OverlayVisibleClick`. Instance `Click` is `InstanceVisibleClick`. The toggle is the rightmost control on the child grid.

## SharedSizeGroups

`Grid.SetIsSharedSizeScope` is set true on the `PageTree` element in `PlacePageVisible` and in `UseChildColumns`. The group names are `ChildIcon`, `ChildTotal`, `ChildColor`, and `ChildVisible`.

| Group | Who participates |
| --- | --- |
| `ChildIcon` | Child shared grid column 0, the badge border |
| `ChildTotal` | Child shared grid column 2, the total text |
| `ChildColor` | Child shared grid column 3, the swatch |
| `ChildVisible` | Child shared grid column 4, the lightbulb toggle |

`ChildIcon`, `ChildTotal`, `ChildColor`, and `ChildVisible` have columns only on overlay and instance rows. `PageFace` has no shared-size group. The page name star column, the child name star column, and folder rows have no group. The summary list has no group.

## Summary list

`ListBox` `PageItems` is declared in `MainWindow.xaml` under the tree. It has no item template. `ListRowFormat.Fill` in `src/Workbench.Editor/List/ListRowFormat.cs` clears `PageItems.Items` and adds one `ListBoxItem` per instance. The item's `Tag` is the `GeometryInstance`, `HorizontalContentAlignment` is stretch, and `Content` is the grid from `Row`.

`Row` builds a five-column `Grid`: auto, star, auto, 24 px, 24 px. No `SharedSizeGroup`. There is no empty trailing column.

- Column 0. `Image` from `ListRowFormat.Icon("Linear16.png")`, 16 by 16, margin `0,0,4,0`, hit-test invisible.
- Column 1. `TextBlock` of `InstanceToolName(instance)`, character ellipsis. `instance.Name` is not the display text.
- Column 2. `TextBlock` of `ListRowFormat.FormatLength(feet)`, right and center aligned. `FormatLength` prints invariant `0.0` plus ` FT`.
- Column 3, 24 px. `Button` swatch, 14 by 14, margin 0, horizontally and vertically centered, black border thickness 1, `ListRowFormat.PlainButton`, background `ListRowFormat.Swatch(instance.Color)`, `Tag` the instance.
- Column 4, 24 px. `ToggleButton`, 16 by 16, margin 0, horizontally and vertically centered, `ListRowFormat.IconToggle`, `IsChecked` from the visible flag, `Tag` the instance. `ApplyVisibleFace` sets `Lightbulb16.png` or `Lightbulb16_Off.png`.

`MainWindow.OnContentRendered` in the same file wires `PageItems` once: `OnSummaryChromeDown`, `OnSummaryChromeUp`, `ListOpenSheet.Attach` with `summary: false`, and `ReloadInstanceLists` on `Activated` and immediately. A summary row click calls `SelectInstanceChildren` in `MainWindow.PageTree.Select.cs`. That clears every page-tree mark and selects each instance child whose instance id matches the row. The click does not arm a tool and does not change the active page. The swatch and Visible toggle still take their own clicks. `ReloadInstanceLists` loads `GeometryStore.LoadJob`, keeps one row per instance id through `PageList`, calls `LoadInstanceToolNames`, and calls `Fill` with `JobLength` (the sum of `section.Length`), `InstanceShown`, and `InstanceToolName`.

`RefreshSummaryVisible` in `MainWindow.PageTree.Instance.cs` sets the existing toggle's `IsChecked`. `PaintSummaryColor` sets the existing swatch's background through `ListRowFormat.Swatch`. Neither method rebuilds the grid.

## Page pane chrome

The left column is `PagePaneColumn`. Its width is 208 so the nine 16 px toolbar buttons and the eight 8 px gaps fit. The column grid has two rows. Row 0 is the header: `TextBlock` "Pages" on the left, and a 16 px button on the right whose image is `Collapse16.png`. That button is `PagePaneCollapseClick`. Row 1 is `PagePane`, the grid that holds the toolbar, the search row, the tree, the row splitter, and `PageItems`.

`PagePaneCollapseClick` hides `PagePane` and `PagePaneSplitter` and sets `PagePaneColumn` to Auto, which leaves the header. The same button shows them again and restores the column width from before the hide.

The toolbar is the horizontal `StackPanel` above the tree. Its buttons are 16 px, with an 8 px right margin on every button except the last. Left to right: `New_Folder16.png` (`NewFolderClick`), `Add_Pages16.png` (`AddPagesClick`), `Delete16.png` (`DeletePageClick`), `Properties16.png` (disabled), `Sort16.png` (disabled), `Expand16.png` (`ExpandFoldersClick`), `Collapse16.png` (`CollapseFoldersClick`), `New_Tab16.png` (`NewTabClick`), `New_Window16.png` (`NewWindowClick`). `NewWindowClick` calls `OpenPageInWindow` with the selected node, the same method the page right-click uses.

`Collapse16.png` is `icons/Page Icons/Collapse.png`. The other nine names match that folder: `New_Folder16.png`, `Add_Pages16.png`, `Delete16.png`, `Properties16.png`, `Sort16.png`, `Expand16.png`, `New_Tab16.png`, `New_Window16.png`, and `Cancel16.png`.

The search row is under the toolbar: `TextBlock` "Search:", `TextBox` `PageTreeSearch`, and a button whose image is `Cancel16.png`. `PageTreeSearchChanged` stores the text and calls `ApplyPageTreeQuery`. The cancel button clears the box, which runs that same method with an empty query.

`ApplyPageTreeQuery` sets `PageTreeNode.SearchShown`. A node is shown when the query is empty, when its name contains the query (ordinal, case-insensitive), or when a descendant's name does. `PageTree.ItemContainerStyle` collapses a `TreeViewItem` whose `SearchShown` is false. The header template, the shared-size groups, and the selection handlers are unchanged.

## Packet

- Pages header, icon toolbar, and search bar added. The collapse button hides and restores the grid that holds the tree and the summary. Search filters by name. Cancel clears it. `Collapse16.png` is `icons/Page Icons/Collapse.png`.
- Files: src/Workbench.Editor/MainWindow.xaml, src/Workbench.Editor/MainWindow.PageTree.cs, src/Workbench.Editor/Icons/New_Folder16.png, src/Workbench.Editor/Icons/Add_Pages16.png, src/Workbench.Editor/Icons/Delete16.png, src/Workbench.Editor/Icons/Properties16.png, src/Workbench.Editor/Icons/Sort16.png, src/Workbench.Editor/Icons/Expand16.png, src/Workbench.Editor/Icons/Collapse16.png, src/Workbench.Editor/Icons/New_Tab16.png, src/Workbench.Editor/Icons/New_Window16.png, src/Workbench.Editor/Icons/Cancel16.png, src/Workbench.Editor/Workbench.Editor.csproj, files.csv, .ai/HANDOFF.md, .ai/STATUS.md
- Deviation: none
