Success: On Advanced and Developer, clicking the formula cell of a property whose Type is Color opens the same color picker the form uses. The chosen hex is written to Formula. Other types are unchanged.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Editor/Properties/AdvancedTree.xaml.cs, src/Workbench.Editor/Properties/DeveloperView.xaml.cs, src/Workbench.Editor/Properties/FormFields.Color.cs
Deviation: none
Notes for next session:
- ColorField.TryPick is the only color picker. The form box and both formula grids call it.
- The hex is applied by the existing cell-end write. Developer stores DefaultProperty and reloads the row before the cell refreshes. Advanced assigns the dialog draft, then the cell refreshes.
- Text, Number, CheckBox, and Memo formula cells still use the grid editor.
