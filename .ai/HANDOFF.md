Success: Replace the package reference with SixLabors.ImageSharp 3.2.1. Confirm the six NU1902/NU1903 messages are gone and the designer language server no longer reports them as errors on NewJob.xaml.
Files: src/Workbench.Domain/Workbench.Domain.csproj, files.json, .ai/STATUS.md, .ai/HANDOFF.md
Deviation: none
Notes for next session:
- Workbench.Domain directly references SixLabors.ImageSharp 3.2.1. Solution restore reports none of the six NU1902/NU1903 advisories.
- Debug builds warn that no Six Labors license was found and continue. Release builds of Workbench.Domain require a license.
- Untracked Directory.Build.props still suppresses those six advisories locally and was left unstaged.
