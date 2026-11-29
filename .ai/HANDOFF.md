Success: Split PageStore.Rename.cs so each new file holds one concern. No behavior change.
Files: src/Workbench.Data/PageStore.Rename.cs, src/Workbench.Data/PageStore.List.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- PageStore.Rename.cs and PageStore.List.cs are one PageStore partial. Private members stay visible across them.
- List stays on PageStore.List.cs and still calls OpenRename and RequirePage. Rename methods stay on PageStore.Rename.cs.
- PageRenameRow stays in PageStore.Rename.cs. Callers still use new PageStore().List().
