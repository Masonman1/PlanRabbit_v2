# HANDOFF
Last completed: Advanced grid shows PlanSwift columns and visual group headers by AdvancedGroup
Files: src/Workbench.Editor/Properties/AdvancedTree.xaml, src/Workbench.Editor/Properties/AdvancedTree.xaml.cs, files.json, .ai/STATUS.md, .ai/HANDOFF.md, .ai/STATE.md
Deviation: none
Notes for next session:
- Group captions are SfDataGrid GroupColumnDescriptions on AdvancedGroup, format {Key}, expanded, and the group drop area stays hidden. The AdvancedGroup column stays visible.
- Formula is the only editable column. It still writes GeometryBag.Value, DefaultProperty.Formula, or ToolBag.Formula. Name, units, Result, Lock, Lightbulb, and AdvancedGroup are display-only.
- Output Units is PropertyRecord.Units. Lock is Locked. Lightbulb is Input. Input Units and Result have no field on the row this grid already reads, so those cells stay blank. An instance bag has no AdvancedGroup, so those rows share one empty group.
