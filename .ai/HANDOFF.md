Success: Add five store-level tests for page-delete cascade, preference defaults, a missing instance key, an unknown SaveTool type, and CopyOnce missing keys.
Files: src/Workbench.Tests/Data/Job/PageDeleteCascadeTests.cs, src/Workbench.Tests/Data/Preference/PreferenceDefaultTests.cs, src/Workbench.Tests/Data/Property/WriteInstanceMissingKeyTests.cs, src/Workbench.Tests/Data/Property/SaveToolTypeTests.cs, src/Workbench.Tests/Data/Job/JobCopyOnceTests.cs, files.json, .ai/STATUS.md, .ai/HANDOFF.md
Deviation: none
Notes for next session:
- Tests use a temp catalog or JobFolder.Create. They do not open an old catalog or bag shape.
- AppCatalog, AppPreference, and JobStore are constructed with the temp catalog path.
- CopyOnce is the JobBag and JobPrice writer. The test reads those rows from the job sqlite.
