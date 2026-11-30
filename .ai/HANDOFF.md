Success: Add folder-taking versions of the PageStore and PageOverlay methods that still read OpenFolder internally. Keep the existing parameterless versions as thin wrappers that still read the static. No Editor callers change. Solution still builds.
Files: src/Workbench.Data/PageStore.Delete.cs, src/Workbench.Data/PageStore.Level.cs, src/Workbench.Data/PageStore.Rename.cs, src/Workbench.Data/PageStore.Rotate.cs, src/Workbench.Data/PageStore.Scale.cs, src/Workbench.Data/PageOverlay.cs, files.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- Parameterless PageStore Delete, Level, LevelOf, Rename, Rotate, RotationOf, Scale, and TryScale call the For methods with JobStore.OpenFolder.
- Parameterless PageOverlay Listed, Place, Lock, SetColor, SetVisible, and Delete do the same. OpenFolder stays.
- OpenRename and OpenJob take the folder. ListedFor holds the old Read body. Editor callers are unchanged.
