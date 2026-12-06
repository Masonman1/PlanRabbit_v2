Success: Creating a property succeeds when DecimalPlaces is left blank. Blank is stored as 0. An entered number is stored as entered. Existing edit behavior is unchanged.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Editor/Properties/EditPropertyDialog.cs
Deviation: none
Notes for next session:
- EditPropertyDialog.AcceptClick is the only DecimalPlaces parse. A blank create stores 0. Edit requires a valid integer.
- Developer New and Advanced New both store the integer that dialog returns.
- DecimalPlaces is INTEGER NOT NULL DEFAULT 0.
