Success: Home ribbon Linear creates a new instance with its own bag.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Editor/Properties/FormOpener.cs
Deviation: none
Notes for next session:
- KindOf maps FormOpen.NewInstance to NewInstance even when the draft instance already has an id. Page and summary opens stay ExistingInstance.
- Home Linear still calls StartCustomTool. Save inserts GeometryInstance and GeometryBag through WriteInstance, then Sheet.Arm. Cancel writes nothing and does not arm.
- Templates still opens the default item through ShowToolForm.
