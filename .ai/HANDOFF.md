Success: WriteTiff rollback removes only blank-page rows
Files: src/Workbench.Data/Ingest.WriteTiff.Walk.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- WriteTiff catch deletes Page for the rows inserted by that PDF attempt. It does not call RemoveBlankPage and does not delete PageScale.
- RemoveBlankPage runs only after a blank-page insert succeeds and a later step throws. It deletes that page's PageScale row, then its Page row.
- Import still deletes the TIFF and plan files created by the failed attempt.
