# HANDOFF
Last completed: DeveloperView uses PropertyGrid and evaluates Formula the same way as Advanced (Result not stored)
Files: src/Workbench.Editor/Properties/DeveloperView.xaml, src/Workbench.Editor/Properties/DeveloperView.xaml.cs, src/Workbench.Editor/Properties/AdvancedTree.xaml.cs, files.json, .ai/HANDOFF.md, .ai/STATE.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- DeveloperView hosts PropertyGrid named DeveloperGrid. FormulaMath lives in DeveloperView.xaml.cs. AdvancedTree calls FormulaMath.Results.
- Developer Result is display-only and is not written to DefaultProperty. An instance formula edit still calls WriteFormulaResults.
- Tool and default-property Advanced saves still do not write Result.
