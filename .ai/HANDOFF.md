Success: Remove the remaining dual-path and old-shape fallbacks. The current behavior is the only behavior. No adapters, no “treat missing as empty,” no second create path, no dual scale-caption representations.
Files: src/Workbench.Data/AppCatalog.ToolBag.cs, src/Workbench.Data/PageStore.Delete.cs, src/Workbench.Editor/Page/Legend.cs, src/Workbench.Editor/Job/BlankPage.xaml.cs, src/Workbench.Data/GeometryStore.WriteSection.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- SCHEMA.md still says a ToolBag missing AdvancedGroup or InputUnits is dropped, and a job with no GeometryInstancePage table has no rows to delete.
- Blank-page scale captions and rates come from ScalePresets. The 1/8 inch architectural preset is 8 feet per paper inch.
- WriteSection inserts the section only. WriteInstance is the only instance create.
