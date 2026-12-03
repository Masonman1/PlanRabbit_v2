Success: Page-tree instance selection selects that page's sections and does not mark other pages.
Files: src/Workbench.Editor/MainWindow.InstanceSelect.cs, src/Workbench.Editor/MainWindow.Summary.cs, src/Workbench.Editor/MainWindow.PageTree.Select.cs, files.json, .ai/STATUS.md, .ai/HANDOFF.md
Deviation: none
Notes for next session:
- SelectInstance marks page and instance nodes only when the Takeoff Summary calls it.
- A page-tree instance child opens its page through OpenListed when the active tab is not already that page, then selects sections. It does not walk or mark the tree.
- ReadSection is the only load assignment of GeometrySection.Id and InstanceId.
