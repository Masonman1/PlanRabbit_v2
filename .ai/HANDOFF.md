Success: Fix the empty page tree on job open and restore. Set the phase to Open before Show so BuildPageTree can load pages.
Files: src/Workbench.Editor/Job/JobSession.cs, files.json, .ai/STATUS.md, .ai/HANDOFF.md
Deviation: none
Notes for next session:
- JobSession.Open and Restore set Phase to Open before Show. BuildPageTree still requires Phase == Open.
- A throw from Show still uses the existing catch and Restore paths, which set the phase back.
- Add Pages and page delete still reload through ShowPage, which already requires Phase == Open.
