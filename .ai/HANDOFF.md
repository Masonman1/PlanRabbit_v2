# HANDOFF
Last completed: AdvancedTree uses PropertyGrid
Files: src/Workbench.Editor/Properties/AdvancedTree.xaml, files.json, .ai/HANDOFF.md, .ai/STATE.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- AdvancedTree hosts PropertyGrid named AdvancedGrid. DeveloperView is still an SfDataGrid.
- Widths use Preference property-grid-columns-AdvancedGrid. A missing key leaves the columns unchanged. The header menu toggles IsHidden and keeps the last visible column.
- FormulaMath stays in AdvancedTree. An instance formula edit calls WriteFormulaResults. Tool and default-property saves do not write Result.
