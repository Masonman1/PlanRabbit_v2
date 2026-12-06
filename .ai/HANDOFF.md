Success: After a DecimalPlaces edit on Advanced or Developer, the grid result cell reformats immediately. Close-and-reopen is not required. Round in the formula continues to override.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Editor/Properties/AdvancedTree.xaml.cs
Deviation: none
Notes for next session:
- PropertyGrid.Compute is the display apply point. FormulaMath.Format still formats the result. An outermost Round still overrides DecimalPlaces.
- Advanced EditPropertyClick calls Compute after the edit. Developer ShowStored already calls Compute after the stored row is read back.
- The DecimalPlaces write is unchanged. An instance still cannot edit it.
