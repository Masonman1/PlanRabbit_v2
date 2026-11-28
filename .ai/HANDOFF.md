# HANDOFF
Last completed: Create PropertyGrid class that owns shared grid behavior
Files: src/Workbench.Editor/Properties/PropertyGrid.cs, files.json, .ai/HANDOFF.md, .ai/STATE.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- PropertyGrid is not hosted. AdvancedTree and DeveloperView still use SfDataGrid.
- ApplyWidths reads Preference property-grid-columns or property-grid-columns-<Name>. A missing key leaves the host columns unchanged. The header menu toggles column IsHidden and keeps the last visible column.
- FormulaMath stays in AdvancedTree. PropertyGrid does not evaluate or store Result.
