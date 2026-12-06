Success: A property whose Type is Color shows a color swatch only. The hex is stored but not shown. Clicking the swatch opens the same picker. The chosen color updates the swatch and is written to Formula.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Editor/Properties/DeveloperView.xaml.cs, src/Workbench.Editor/Properties/FormFields.Color.cs, src/Workbench.Editor/Properties/FormView.xaml.cs, src/Workbench.Editor/Properties/PropertyTypeHost.cs
Deviation: none
Notes for next session:
- ColorField is the only swatch and the only picker. TryPick still opens ColorDialog.
- The form and Advanced paint that swatch after Formula is written on the draft. Developer writes DefaultProperty, reloads the row, then the swatch binding paints.
- Text, Number, CheckBox, and Memo editors are unchanged.
