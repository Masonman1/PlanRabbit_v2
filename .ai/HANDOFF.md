Success: Retarget the solution to net10.0 / net10.0-windows and move Syncfusion to a 35.x version that includes the net10.0 target.
Files: .ai/HANDOFF.md, .ai/STATUS.md, .vscode/launch.json, files.json, src/Workbench.Data.Tests/Workbench.Data.Tests.csproj, src/Workbench.Data/Workbench.Data.csproj, src/Workbench.Domain/Workbench.Domain.csproj, src/Workbench.Editor/Workbench.Editor.csproj, src/Workbench.Raster/Workbench.Raster.csproj, tools/Metrics/Metrics.csproj
Deviation: none
Notes for next session:
- WPF projects target net10.0-windows. Data, Domain, and Raster target net10.0. The raster copy path and launch.json use those folders.
- Syncfusion.SfGrid.WPF 35.2.15 restores lib/net10.0-windows7.0. App.xaml.cs still registers SYNCFUSION_LICENSE_KEY and does not store the key.
- The Syncfusion trial dialog still appears with the existing environment key. It also appeared on 35.1.46.
