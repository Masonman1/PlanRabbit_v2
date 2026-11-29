Success: Split JobStore.Open.cs so each new file holds one concern. No behavior change.
Files: src/Workbench.Data/JobStore.Open.cs, src/Workbench.Data/JobStore.Open.Core.cs, src/Workbench.Data/JobStore.Open.PageIds.cs, src/Workbench.Data/JobStore.Open.JobFile.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- JobStore.Open.cs is gone. The three files are one JobStore partial. Private members stay visible across them.
- Open, list, JobRecord, WriteHeader, and Connect stay on JobStore.Open.Core.cs. Move still calls WriteHeader and Connect.
- PageIds stays on JobStore.Open.PageIds.cs and reads _held. JobFile stays on JobStore.Open.JobFile.cs and reads OpenFolder.
