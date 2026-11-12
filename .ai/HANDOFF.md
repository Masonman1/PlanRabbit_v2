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
- Column 2, pixel width `PageFaceGap + PageFaceButton` (24), no shared-size group. `Image` `PageScale`, source `Scaled16.png`, 16 by 16, margin 0, horizontally and vertically centered, column 2. `ShowPageScale` sets `Visibility` to visible when `PageStore.TryScale` returns true for the page id, and collapsed otherwise. The column keeps its width while the image is collapsed. After `SheetView.Scale` writes `PageScale`, it calls `ShowPageVisible` for that page id, which runs `ShowPageScale`.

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

The left column is `PagePaneColumn`. Its width is 208. The column grid has two rows. Row 0 is the header grid: `TextBlock` "Pages" on the left, and a 16 px button on the right whose image is `Collapse16.png`. The header grid margin is `4,4,4,0`. That button is `PagePaneCollapseClick`. Row 1 is `PagePane`, the grid that holds the toolbar, the search row, the tree, the row splitter, and `PageItems`.

`PagePaneCollapseClick` hides `PagePane` and `PagePaneSplitter` and sets `PagePaneColumn` to Auto, which leaves the header. The same button shows them again and restores the column width from before the hide.

The toolbar is the horizontal `StackPanel` above the tree. Its margin is `4,4,4,0`. Its buttons are 16 px, with an 8 px right margin on every button except the last. Left to right: `New_Folder16.png` (`NewFolderClick`), `Add_Pages16.png` (`AddPagesClick`), `Delete16.png` (`DeletePageClick`), `Properties16.png` (disabled), `Sort16.png` (disabled), `Expand16.png` (`ExpandFoldersClick`), `Collapse16.png` (`CollapseFoldersClick`), `New_Tab16.png` (`NewTabClick`), `New_Window16.png` (`NewWindowClick`). `NewWindowClick` calls `OpenPageInWindow` with the selected node, the same method the page right-click uses.

`Collapse16.png` is `icons/Page Icons/Collapse.png`. The other nine names match that folder: `New_Folder16.png`, `Add_Pages16.png`, `Delete16.png`, `Properties16.png`, `Sort16.png`, `Expand16.png`, `New_Tab16.png`, `New_Window16.png`, and `Cancel16.png`.

The search row is a grid under the toolbar with margin `4,4,4,4`: `TextBlock` "Search:", `TextBox` `PageTreeSearch`, and a button whose image is `Cancel16.png`. `PageTreeSearchChanged` stores the text and calls `ApplyPageTreeQuery`. The cancel button clears the box, which runs that same method with an empty query.

`ApplyPageTreeQuery` sets `PageTreeNode.SearchShown`. A node is shown when the query is empty, when its name contains the query (ordinal, case-insensitive), or when a descendant's name does. `PageTree.ItemContainerStyle` collapses a `TreeViewItem` whose `SearchShown` is false. The header template, the shared-size groups, and the selection handlers are unchanged.

# Page-tree cleanup

Scan of the page-tree files changed since the three compatibility scans. The shared-column grid and the 16px icon faces are the current construction. The sites below still keep a second shape, a dead branch of the previous face, or a second apply of the same effect.

## Two item-grid shapes

`PinPageTreeRow` in `src/Workbench.Editor/MainWindow.PageTree.OverlaySlot.cs` walks from `NodeRow` to the `TreeViewItem`. On each `Border` named `Bd` it sets `Grid.ColumnSpan` to 2. When the item's first child is a `Grid` with three or more columns, it sets column 1 to star and column 2 to 0. When that grid has two columns, it sets column 1 to star.

The span is the three-column header reshape. The two-column branch is a second reshape of the same item. Both stay in this method. A fallback that keeps a second column shape is a compatibility layer under the clean-code rules.

## Folder flag writes Kind

`PageTreeNode.IsFolder` in `src/Workbench.Editor/MainWindow.PageTree.cs` stores the folder flag and, when the value is true, assigns `PageTreeKind.Folder`. `Kind` is the discriminator for page, folder, overlay, and instance. The initializer comment states that a later `Kind` assignment in the same initializer replaces that write.

`BeginNewFolder` in `src/Workbench.Editor/MainWindow.PageTree.Edit.cs` sets `IsFolder` true, `IsPending` true, and the parent fields. The new folder's `Kind` becomes `Folder` only through that initializer.

These readers still classify a row with the flag:

- `FindPage` in `MainWindow.PageTree.cs` returns the first node whose `IsFolder` is false and whose `Id` equals the page id.
- `CollectInstancePages` in `MainWindow.PageTree.Instance.cs` adds every node whose `IsFolder` is false and whose `Id` is non-empty.
- `CollectMarkedPages` in `MainWindow.PageTree.Select.cs` adds every selected node whose `IsFolder` is false and whose `Id` is non-empty.
- `PageTreeRightClick` in `MainWindow.PageTree.Menu.cs` builds the folder menu when `IsFolder` is true. Overlay and instance rows take the other menu: Open in new tab, Open in window, Ungroup.

`PlacePageVisible` and `PageVisibleClick` require both `Kind == Page` and `IsFolder` false. The flag and the enum are both written and both read. That is a dual write, and the flag remains the adapter that produces `Kind` for a folder built with the flag alone.

## Markup icon and click handlers on a collapsed button

`ShowPageMarkup` in `MainWindow.PageTree.cs` chooses `Markup16.png` or `Markup16_Off.png`, passes that file to `ApplyPageFace`, and then sets the toggle's `Visibility` to collapsed. `ShowPageVisible` calls `ShowPageMarkup` for the `PageMarkup` toggle on every page-face refresh. `EnsurePageMarkup` wires `PageMarkupDown` and `PageMarkupClick`. `PageMarkupClick` sets `IsChecked` false and calls `ShowPageMarkup`. `PageMarkupDown` clears the page-tree press.

The markup column stays `PageFaceGap + PageFaceButton`. Every refresh leaves the toggle collapsed, so the on/off icon stays hidden and the two handlers receive no input. The handlers and the icon choice are the visible markup button. That dead path is still in the file.

## Child visibility toggle is stored and also searched

`PaintInstanceCluster` in `MainWindow.PageTree.Instance.cs` sets `InstanceNodeInfo.VisibleToggle.IsChecked` from `Visible`.

`ApplyPageOverlays` in `MainWindow.PageTree.Overlay.cs` calls `SetVisibleToggle` on the overlay row. `SetVisibleToggle` walks the visual tree, sets `IsChecked` on the first `ToggleButton` whose `Tag` is a `PageTreeNode`, and returns. `OverlayNodeInfo` stores `Id`, `SourcePageId`, `Color`, `Visible`, and `Swatch`.

The instance row names its toggle. The overlay row searches for the first tagged toggle. The search is a second apply of the same checked state.

## Two swatch brushes

`OverlaySwatchBrush` in `MainWindow.PageTree.Overlay.cs` converts the color string and returns `Brushes.Transparent` when the conversion fails. `AddChildSwatch` in `MainWindow.PageTree.OverlaySlot.cs` uses it for the child swatch. `PaintInstanceCluster` uses it when the instance color changes.

`ListRowFormat.Swatch` in `src/Workbench.Editor/List/ListRowFormat.cs` returns `Brushes.Orange` when the string is blank or the conversion fails. `ListRowFormat.Row` uses it for the summary swatch. `PaintSummaryColor` in `MainWindow.PageTree.Instance.cs` uses it for that same summary swatch.

The child column and the summary row each convert the color with their own method, and the failure color differs. A copied helper with a second failure result is a second path.

## Shared-size scope is set in two methods

`PlacePageVisible` in `MainWindow.PageTree.cs` sets `Grid.IsSharedSizeScope` true on `PageTree` before it builds `PageFace`. `UseChildColumns` in `MainWindow.PageTree.OverlaySlot.cs` sets the same property true on `PageTree` before it builds the child grid. One effect has two apply points.

## Summary grid repeats the child columns

`UseChildColumns`, `AddChildTotal`, `AddChildSwatch`, and `AddChildVisible` in `MainWindow.PageTree.OverlaySlot.cs` build the child grid: icon, star name, total, 24px color, 24px visibility, with `ChildIcon`, `ChildTotal`, `ChildColor`, and `ChildVisible`.

`ListRowFormat.Row` builds another five-column grid: `Linear16.png` with a 4px right margin, a star title, a right-aligned length, a 14px swatch, and a 16px lightbulb. The color and visibility columns are `PageFaceGap + PageFaceButton`. That grid has no shared-size group.

The summary grid is a second construction of that column pattern.

## Quiet-chrome properties left on IconToggle buttons

`ListRowFormat.IconToggle` templates a `ToggleButton` as a `Border` with a transparent background and a border thickness of 0. The template supplies those values itself.

`PageFaceToggle` in `MainWindow.PageTree.cs`, `AddChildVisible` in `MainWindow.PageTree.OverlaySlot.cs`, and the summary toggle in `ListRowFormat.Row` assign `IconToggle` and also set `BorderThickness` 0, `BorderBrush` transparent, `Background` transparent, and `Padding` 0. The style is the face. Those property sets are the earlier borderless-button construction, and this template ignores them.

## Overlay scale button has two show hooks

`FillOverlayColumns` in `MainWindow.PageTree.OverlaySlot.cs` subscribes to the node's `PropertyChanged` and, when `IsSelected` changes, calls `ShowOverlayScale`.

`ShowSlotButton` in `MainWindow.PageTree.Overlay.cs` calls `ShowOverlayScale` when the slot's single child is a `Button`. `WatchNodeSlot` calls `ShowSlotButton` after the slot aligns. `SetHotRow` in `MainWindow.PageTree.OverlayHover.cs` calls `ShowSlotButton` for the previous hot row and the new hot row.

`ShowOverlayScale` shows the button when the node is selected or the row is hot. Selection reaches that method from the property handler. Hover reaches it from `ShowSlotButton`. That is a second hook for one visibility effect.

## Start/stop icon page falls through to ScalePageId

`ActiveInstancePage` in `MainWindow.PageTree.Instance.cs` returns `LastPage.ShownPage()` when that string is non-empty, and otherwise returns `Sheet.ScalePageId()`. `ArmedOnPage` uses that id. `ApplyInstanceFace` uses `ArmedOnPage` to choose `OnOffRed16.png` or `OnOffGreen16.png`.

`ScalePageId` returns `LastPage.ShownPage()` when that string is non-empty, and otherwise the page id stored at the front of the open place. The `ShownPage` branch in `ActiveInstancePage` repeats that read. The empty branch keeps the place-derived page as the page that colors the start/stop icon.

## Slot aligner starts the instance painter

`WatchNodeSlot` in `MainWindow.PageTree.OverlaySlot.cs` calls `EnsureInstanceTree` before it fills the row. `EnsureInstanceTree` in `MainWindow.PageTree.Instance.cs` hooks the tree source, `PageItems` collection changes, activation, and `CompositionTarget.Rendering`, then queues `SyncInstanceStructure`. The indent-slot method starts the instance rebuild and the per-frame face painter. Those are a second concern on the slot path.

## Format file also owns the summary window

`ListRowFormat` in `src/Workbench.Editor/List/ListRowFormat.cs` holds length text, the swatch brush, icon load, `IconToggle`, `PlainButton`, and `Row`. The same file holds a `MainWindow` partial: `OnContentRendered`, `OnSummaryChromeDown`, `OnSummaryChromeUp`, `ReloadInstanceLists`, `CommitSummaryVisible`, and `LoadListedInstances`. That partial opens `project.sqlite`, fills `PageItems`, and commits summary visibility. The row format and the window lifetime are two concerns in one file.

## Files with no second column or badge builder

`MainWindow.PageTree.Drag.cs` and `MainWindow.PageTree.DragMark.cs` read the item header and draw the drop mark.

`MainWindow.PageTree.Expand.cs` and `MainWindow.PageTree.TabView.cs` expand and restore folders through `IsFolder`.

`MainWindow.PageTree.OverlayHover.cs` sets `PageTreeHover.IsHot` and calls `ShowSlotButton`.

`src/Workbench.Editor/Scale/SheetView.Scale.cs` writes `PageScale` and calls `ShowPageVisible` for that page id. `ShowPageVisible` runs `ShowPageScale`.

## Packet

- Focused cleanup scan of the page-tree work done since the three compatibility scans. The findings are under Page-tree cleanup.
- Files: .ai/HANDOFF.md, .ai/STATUS.md. files.csv was refreshed from src/ with bin/ and obj/ skipped. Committed src rows already matched. Unstaged icon bytes outside the allow list were left out of the inventory, and files.csv was not part of the commit.
- Deviation: none
