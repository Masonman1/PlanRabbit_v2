# HANDOFF
Last completed: Developer grid shows PlanSwift columns (with Group) and visual group headers by Group
Files: src/Workbench.Editor/Properties/DeveloperView.xaml, src/Workbench.Editor/Properties/DeveloperView.xaml.cs, files.json, .ai/STATUS.md, .ai/HANDOFF.md, .ai/STATE.md
Deviation: none
Notes for next session:
- Group captions are SfDataGrid GroupColumnDescriptions on Group, format {Key}, expanded, and the group drop area stays hidden. The Group column stays visible.
- Formula is the only editable column. It writes DefaultProperty.Formula through WriteDefaultProperty. Name is Label. Output Units is Units. Lock is Locked. Lightbulb is Input. Input Units and Result stay blank. AdvancedGroup is display-only.
- Add, Delete, and Import are unchanged.
