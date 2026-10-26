# Handoff

Created in C:\PlanRabbit_v2. Nothing was read from or copied from C:\PlanRabbit.

- Solution: PlanWorkbench.sln
- Projects: Workbench.Editor (WPF), Workbench.Domain (classlib), Workbench.Data (classlib)
- References: Editor -> Domain, Editor -> Data, Data -> Domain
- Packages: CommunityToolkit.Mvvm 8.4.2, Microsoft.Data.Sqlite 10.0.12, Dapper 2.1.86, SixLabors.ImageSharp 3.1.12
- SUITE_CONTEXT.md and outline.csv were created with the specified starter content

Outline expansion for one Linear section. Existing rows REC-01, SEL-01, SEL-02, PROP-01, and DATA-01 were kept. Rows added:

- REC-02, REC-03, REC-04
- SEL-03, SEL-04, SEL-05
- PAINT-01, PAINT-02, PAINT-03
- LIST-01, LIST-02, LIST-03
- PROP-02
- DATA-02, DATA-03, DATA-04

The installed SDK is 9.0.320, so `dotnet new` set TargetFramework to net9.0 (Editor: net9.0-windows). SUITE_CONTEXT.md still says .NET 8. No net8 targeting pack is installed, so the projects were left on the SDK default.

Template sources from `dotnet new` (App.xaml, MainWindow, AssemblyInfo, Class1.cs) stay on disk so the solution builds. They are outside the allowed commit list.
