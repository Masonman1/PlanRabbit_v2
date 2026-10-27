- Last completed: SNAP-02 file and outline row. If no vertex is inside range, two green guidelines that cross inside it store the crossing. This commit adds src/Workbench.Editor/Snap/SheetView.SnapCrossing.cs and sets outline.csv SNAP-02 to Done with Lines 59. The click that calls SnapCrossing remains an unstaged edit in SheetView.GeometryRecordClick.cs. GUIDE-02 was already on origin/main. outline.csv in this commit also sets REC-01 Lines to 59.
- Files touched in that change: src/Workbench.Editor/Snap/SheetView.SnapCrossing.cs, outline.csv, .ai/HANDOFF.md, .ai/STATE.md.
- Deviation: none.

## Full audit

ProposedFile paths resolve as Editor/ to src/Workbench.Editor/, Domain/ to src/Workbench.Domain/, and Data/ to src/Workbench.Data/. Status values are from the working copy of outline.csv. exists=yes means the file is on disk. tracked=yes means git ls-files lists it.

REC-01 Status=Done ProposedFile=Editor/Record/SheetView.GeometryRecordClick.cs exists=yes tracked=yes
SEL-01 Status=Done ProposedFile=Editor/Select/SheetView.GeometrySelectClick.cs exists=yes tracked=yes
SEL-02 Status=Done ProposedFile=Editor/Select/SheetView.GeometrySelectControlClick.cs exists=yes tracked=yes
PROP-01 Status=Done ProposedFile=Domain/GeometryBagCopy.cs exists=yes tracked=yes
DATA-01 Status=Done ProposedFile=Data/GeometryStore.LoadPage.cs exists=yes tracked=yes
REC-02 Status=Done ProposedFile=Editor/Record/SheetView.GeometryRecordMove.cs exists=yes tracked=yes
REC-03 Status=Done ProposedFile=Editor/Record/SheetView.GeometryFinishClick.cs exists=yes tracked=yes
REC-04 Status=Done ProposedFile=Editor/Record/SheetView.GeometryRecordCancel.cs exists=yes tracked=yes
SEL-03 Status=Done ProposedFile=Editor/Select/SheetView.GeometrySelectShiftClick.cs exists=yes tracked=yes
SEL-04 Status=Done ProposedFile=Editor/Select/SheetView.GeometrySelectWindow.cs exists=yes tracked=yes
SEL-05 Status=Done ProposedFile=Editor/Select/SheetView.GeometryDeleteKey.cs exists=yes tracked=yes
PAINT-01 Status=Done ProposedFile=Editor/Paint/SheetView.PaintSections.cs exists=yes tracked=yes
PAINT-02 Status=Done ProposedFile=Editor/Paint/SheetView.PaintDraft.cs exists=yes tracked=yes
PAINT-03 Status=Done ProposedFile=Editor/Paint/SheetView.PaintVertices.cs exists=yes tracked=yes
LIST-01 Status=Done ProposedFile=Editor/List/MainWindow.PageList.cs exists=yes tracked=yes
LIST-02 Status=Done ProposedFile=Editor/List/MainWindow.SummaryList.cs exists=yes tracked=yes
LIST-03 Status=Done ProposedFile=Editor/List/MainWindow.PageListSelect.cs exists=yes tracked=yes
PROP-02 Status=Done ProposedFile=Editor/Properties/InstanceSheet.cs exists=yes tracked=yes
DATA-02 Status=Done ProposedFile=Data/GeometryStore.WriteSection.cs exists=yes tracked=yes
DATA-03 Status=Done ProposedFile=Data/GeometryStore.DeleteSection.cs exists=yes tracked=yes
DATA-04 Status=Done ProposedFile=Data/GeometryStore.LoadJob.cs exists=yes tracked=yes
PAGE-01 Status=Done ProposedFile=Editor/Page/SheetView.PageOpen.cs exists=yes tracked=yes
PAGE-02 Status=Draft ProposedFile=Editor/Page/SheetView.PageTransform.cs exists=no tracked=no
TOOL-01 Status=Done ProposedFile=Editor/Tool/MainWindow.ToolArm.cs exists=yes tracked=yes
TOOL-02 Status=Draft ProposedFile=Editor/Tool/MainWindow.ToolDisarm.cs exists=no tracked=no
SNAP-01 Status=Done ProposedFile=Editor/Snap/SheetView.Snap.cs exists=yes tracked=yes
ORTHO-01 Status=Done ProposedFile=Editor/Ortho/SheetView.Ortho.cs exists=yes tracked=yes
SCALE-01 Status=Done ProposedFile=Editor/Scale/SheetView.Scale.cs exists=yes tracked=yes
SCALE-02 Status=Done ProposedFile=Editor/Scale/SheetView.ScaleCalibrate.cs exists=yes tracked=yes
PASTE-01 Status=Draft ProposedFile=Editor/Paste/SheetView.GeometryPasteSame.cs exists=no tracked=no
PASTE-02 Status=Draft ProposedFile=Editor/Paste/SheetView.GeometryPasteNew.cs exists=no tracked=no
PASTE-03 Status=Draft ProposedFile=Editor/Paste/SheetView.GeometryPasteCorner.cs exists=no tracked=no
GUIDE-01 Status=Done ProposedFile=Editor/Guide/SheetView.GeometryGuide.cs exists=yes tracked=yes
GUIDE-02 Status=Done ProposedFile=Editor/Guide/SheetView.GeometryGuideLock.cs exists=yes tracked=yes
JOB-01 Status=Draft ProposedFile=Domain/JobBag.cs exists=no tracked=no
JOB-02 Status=Draft ProposedFile=Data/JobStore.WriteBag.cs exists=no tracked=no
CAT-01 Status=Draft ProposedFile=Domain/PropertyCatalog.cs exists=no tracked=no
TOOL-03 Status=Draft ProposedFile=Editor/Tool/MainWindow.ToolPick.cs exists=no tracked=no
TOOL-04 Status=Draft ProposedFile=Editor/Tool/SheetView.GeometryDraftKind.cs exists=no tracked=no
REC-05 Status=Draft ProposedFile=Editor/Record/SheetView.GeometryRecordBox.cs exists=no tracked=no
REC-06 Status=Draft ProposedFile=Editor/Record/SheetView.GeometryRecordArc.cs exists=no tracked=no
REC-07 Status=Draft ProposedFile=Editor/Record/SheetView.GeometryRecordCircle.cs exists=no tracked=no
REC-08 Status=Draft ProposedFile=Editor/Record/SheetView.GeometryRecordTyped.cs exists=no tracked=no
REC-09 Status=Draft ProposedFile=Editor/Record/SheetView.GeometryFinishLastPoint.cs exists=no tracked=no
SEL-06 Status=Done ProposedFile=Editor/Select/SheetView.GeometrySelectClear.cs exists=yes tracked=yes
SEL-07 Status=Draft ProposedFile=Editor/Select/SheetView.GeometryVertexDrag.cs exists=no tracked=no
SEL-08 Status=Draft ProposedFile=Editor/Select/SheetView.GeometrySectionMove.cs exists=no tracked=no
SEL-09 Status=Draft ProposedFile=Editor/Select/SheetView.GeometryPointEdit.cs exists=no tracked=no
SEL-10 Status=Draft ProposedFile=Editor/Select/SheetView.GeometryPointInsert.cs exists=no tracked=no
SEL-11 Status=Draft ProposedFile=Editor/Select/SheetView.GeometryContext.cs exists=no tracked=no
SEL-12 Status=Draft ProposedFile=Editor/Select/SheetView.GeometryEdgeContext.cs exists=no tracked=no
SNAP-02 Status=Done ProposedFile=Editor/Snap/SheetView.SnapCrossing.cs exists=yes tracked=yes
SNAP-03 Status=Draft ProposedFile=Editor/Snap/SheetView.SnapEdge.cs exists=no tracked=no
PAINT-04 Status=Draft ProposedFile=Editor/Paint/SheetView.MeasureCard.cs exists=no tracked=no
PAINT-05 Status=Draft ProposedFile=Editor/Paint/SheetView.Crosshair.cs exists=no tracked=no
LIST-04 Status=Done ProposedFile=Editor/List/MainWindow.PageListLength.cs exists=yes tracked=yes
LIST-05 Status=Done ProposedFile=Editor/List/MainWindow.SummaryListLength.cs exists=yes tracked=yes
PASTE-04 Status=Draft ProposedFile=Editor/Paste/SheetView.GeometryPasteGhost.cs exists=no tracked=no
PASTE-05 Status=Draft ProposedFile=Editor/Paste/SheetView.GeometryPasteKey.cs exists=no tracked=no
PASTE-06 Status=Draft ProposedFile=Editor/Paste/SheetView.GeometryPasteCancel.cs exists=no tracked=no
PASTE-07 Status=Draft ProposedFile=Editor/Paste/SheetView.GeometryPastePage.cs exists=no tracked=no
PASTE-08 Status=Draft ProposedFile=Editor/Paste/MainWindow.Duplicate.cs exists=no tracked=no
PROP-03 Status=Done ProposedFile=Editor/Properties/InstanceSheet.Length.cs exists=yes tracked=yes
PROP-04 Status=Done ProposedFile=Editor/Properties/InstanceSheet.Save.cs exists=yes tracked=yes

Untracked or extra files under src/, excluding build output:

- untracked extra src/Workbench.Data/Class1.cs
- extra src/Workbench.Data/GeometryStore.EnsureSchema.cs
- extra src/Workbench.Data/GeometryStore.Open.cs
- extra src/Workbench.Data/GeometryStore.ReadSection.cs
- extra src/Workbench.Data/Workbench.Data.csproj
- untracked extra src/Workbench.Domain/Class1.cs
- extra src/Workbench.Domain/GeometryBag.cs
- extra src/Workbench.Domain/GeometryDraft.cs
- extra src/Workbench.Domain/GeometryInstance.cs
- extra src/Workbench.Domain/GeometryLength.cs
- extra src/Workbench.Domain/GeometrySection.cs
- extra src/Workbench.Domain/Workbench.Domain.csproj
- extra src/Workbench.Editor/App.xaml
- extra src/Workbench.Editor/App.xaml.cs
- untracked extra src/Workbench.Editor/AssemblyInfo.cs
- extra src/Workbench.Editor/MainWindow.xaml
- extra src/Workbench.Editor/MainWindow.xaml.cs
- extra src/Workbench.Editor/SheetView.xaml
- extra src/Workbench.Editor/SheetView.xaml.cs
- extra src/Workbench.Editor/Workbench.Editor.csproj

355 further untracked extra files are build output under src/Workbench.Data/bin, src/Workbench.Data/obj, src/Workbench.Domain/bin, src/Workbench.Domain/obj, src/Workbench.Editor/bin, and src/Workbench.Editor/obj.

## Commit audit

git status before this commit: on branch main, up to date with origin/main. git log -1 --oneline was `6b2b3cc GUIDE-02: green line locks the pointer onto that line`. HEAD and origin/main were both 6b2b3cc8c143cf006d72b5c288c910319a70cb0e. Modified: .ai/HANDOFF.md, .ai/STATE.md, outline.csv, src/Workbench.Editor/Record/SheetView.GeometryRecordClick.cs, src/Workbench.Editor/Record/SheetView.GeometryRecordMove.cs. Untracked: .vscode/, src/Workbench.Data/Class1.cs, src/Workbench.Domain/Class1.cs, src/Workbench.Editor/AssemblyInfo.cs, src/Workbench.Editor/Snap/SheetView.SnapCrossing.cs, and bin/ plus obj/ under the three projects. src/Workbench.Editor/Guide/SheetView.GeometryGuideLock.cs was already tracked and had no local edit.

A commit was made. It stages .ai/HANDOFF.md, .ai/STATE.md, outline.csv, and src/Workbench.Editor/Snap/SheetView.SnapCrossing.cs. Record click and move stay unstaged. Build output, Class1.cs, AssemblyInfo.cs, and .vscode stay untracked.

Recent packets edited the worktree and stopped without committing. The GUIDE-02 commit took the lock file and its outline row only, so the committed handoff and state still named the earlier guide result. The local audit was written against 3d31b70 and still called the lock file untracked. SNAP-02's new file was never staged. Its call site is in SheetView.GeometryRecordClick.cs, which this packet does not allow, so that edit stays uncommitted.
