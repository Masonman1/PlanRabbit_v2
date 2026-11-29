Success: Split FormFields.cs so each new file holds one concern. No behavior change.
Files: src/Workbench.Editor/Properties/FormFields.cs, src/Workbench.Editor/Properties/FormFields.Factory.cs, src/Workbench.Editor/Properties/FormFields.Layout.cs, src/Workbench.Editor/Properties/FormFields.Chrome.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- FormFields is one static partial class. Factory is Create only. Layout loads and saves gap, leading, extent, and field points. Chrome owns snap, place, padding, and the handle adorners.
- Width and height stay in memory on the chrome partial. MainWindow still mirrors them through SetWidth and SetHeight.
- Private members stay visible across the three partials. Callers outside FormFields are unchanged.
