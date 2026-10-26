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

Commit 8e2ba8dbf92e661bedfc3a523c632d87dea2016b ("Expand outline.csv with core Linear rows.") is on origin main. The push succeeded. Origin HEAD is no longer b726c02.

Page, tool, snap, ortho, and scale rows added. Every existing row was kept. Rows added:

- PAGE-01, PAGE-02
- TOOL-01, TOOL-02
- SNAP-01
- ORTHO-01
- SCALE-01, SCALE-02

Commit 7de26d4bf02faf61717aec1b386104995bf588ef ("Add page, tool, snap, ortho, and scale rows to outline.csv.") is on origin main. The push succeeded.

Paste, guidelines, and job-bag rows added. Every existing row was kept. Rows added:

- PASTE-01, PASTE-02, PASTE-03
- GUIDE-01, GUIDE-02
- JOB-01, JOB-02
- CAT-01

Commit daddf7eba15141a27ef1ab7d1d0d7db69b899b01 ("Add paste, guidelines, and job-bag rows to outline.csv.") is on origin main. The push succeeded.

Core Domain types added:

- src/Workbench.Domain/GeometrySection.cs
- src/Workbench.Domain/GeometryInstance.cs
- src/Workbench.Domain/GeometryDraft.cs
- src/Workbench.Domain/GeometryBag.cs

Commit 6c38773919518c0ca99320a36b79d8cc964c129b ("Add GeometrySection, GeometryInstance, GeometryDraft, and GeometryBag.") is on origin main. The push succeeded.

Geometry store methods added:

- src/Workbench.Data/GeometryStore.LoadPage.cs
- src/Workbench.Data/GeometryStore.WriteSection.cs
- src/Workbench.Data/GeometryStore.DeleteSection.cs
- src/Workbench.Data/GeometryStore.LoadJob.cs

Commit e2a33662fefe54feee358a326f6dd048dda0d892 ("Add GeometryStore load, write, and delete methods.") is on origin main. The push succeeded.

Geometry length added:

- src/Workbench.Domain/GeometryLength.cs

Commit 19741e0a078da155a684a4c515583d3d9dd938be ("Add GeometryLength for section length from points.") is on origin main. The push succeeded.

WriteSection stores length from GeometryLength:

- src/Workbench.Data/GeometryStore.WriteSection.cs
- WriteSection calls GeometryLength.Feet with the section and the page scale, then stores that length.
- When the page scale is unset, the stored length is 0.

Commit bcbee33d227cfb8f412d13dc403f9d21ad86465d ("WriteSection stores length from GeometryLength.") is on origin main. The push succeeded.

Page open loads Geometry sections:

- src/Workbench.Editor/Page/SheetView.PageOpen.cs
- SheetView.PageOpen calls GeometryStore.LoadPage for the selected page and holds the returned sections.
- The method does not reference any old Draw or payload type.

Commit 05d4b66af50d4a190b66d5b92e1cd5adb8e66d0e ("Page open loads Geometry sections.") is on origin main. The push succeeded.

Record click adds a point to the Geometry draft:

- src/Workbench.Editor/Record/SheetView.GeometryRecordClick.cs
- GeometryRecordClick, while Linear is armed, adds one GeometryPoint to the open GeometryDraft.
- The method does not start a window and does not reference any old Draw or payload type.

The installed SDK is 9.0.320, so `dotnet new` set TargetFramework to net9.0 (Editor: net9.0-windows). SUITE_CONTEXT.md still says .NET 8. No net8 targeting pack is installed, so the projects were left on the SDK default.

Template sources from `dotnet new` (App.xaml, MainWindow, AssemblyInfo, Class1.cs) stay on disk so the solution builds. They are outside the allowed commit list.
