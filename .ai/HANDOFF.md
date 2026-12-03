Success: Add a .vscode/launch.json (or tasks.json) so F5 runs Workbench.Editor without the C# Dev Kit WriteProjectDataSliceTask. No source changes.
Files: .vscode/launch.json, .ai/HANDOFF.md, .ai/STATUS.md
Deviation: none
Notes for next session:
- Plan Workbench is a coreclr launch of src/Workbench.Editor/bin/Debug/net9.0-windows/Workbench.Editor.dll with no preLaunchTask.
- .vscode/tasks.json, settings.json, and extensions.json stayed untracked and unstaged.
- files.json was outside the allow list and was not refreshed.
