# HANDOFF
Last completed: Developer grid unlocks the stored columns and writes them to DefaultProperty
Files: src/Workbench.Editor/Properties/DeveloperView.xaml, src/Workbench.Editor/Properties/DeveloperView.xaml.cs, src/Workbench.Data/AppCatalog.Property.cs, .ai/HANDOFF.md, .ai/STATE.md, .ai/STATUS.md, files.json
Deviation: none
Notes for next session:
- Name writes Label, Input Units writes InputUnits, Output Units writes Units, Lock writes Locked, Lightbulb writes Input, and Group writes Group. Result stays read-only.
- Group is a dropdown of AppCatalog.KnownGroups. !LinearTotal, !PointCount, and !SegmentCount stay read-only.
- A DefaultProperty table missing Group, AdvancedGroup, or InputUnits is dropped and reseeded on open. ToolBag and GeometryBag write paths were not changed.
