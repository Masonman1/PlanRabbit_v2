Success: Split TitleBand.cs so each new file holds one concern. No behavior change.
Files: src/Workbench.Editor/Page/TitleBand.cs, src/Workbench.Editor/Page/TitleBand.Drop.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- TitleBand.cs holds framing: TitleNeighbor, TitleBand.Rectangle, TitleBand.TryPlace, and the SheetView frame methods. TitleBand.Drop.cs holds DropPageFiles only. Both are one SheetView partial.
- DropPageFiles still clears the prefetch cache, the shown image, and _openPlace. Callers remain ClearShown, OpenJob, MoveJob, and Tabs.Load.
- TitleBand.Drop.cs owns is Drop page files and job is empty. TitleBand.cs owns stays Title band. concerns is 1 on each.
