Success: Add FileNameSanitizer unit tests to the existing Workbench.Data.Tests project.
Files: .ai/HANDOFF.md, .ai/STATUS.md, files.json, src/Workbench.Data.Tests/FileNameSanitizerTests.cs
Deviation: none
Notes for next session:
- Tests for Sanitize and FolderLeaf are only in src/Workbench.Data.Tests/FileNameSanitizerTests.cs.
- PropertyInvariantChecker.cs still owns the existing property facts.
- Empty or whitespace becomes page. Dropped and control runs collapse to one space. Trailing spaces and periods are stripped. CON, PRN, AUX, NUL, COM1-COM9, and LPT1-LPT9 gain a trailing underscore. FolderLeaf prefixes the number and a space.
