# Architecture scans

When a scan is requested, Build reads this file and runs these scans. This file is the only scan list.

- Cross-host behavior: Page tree, the custom-tool panel, and Templates host the shared tree, and the editor and the raster process host ingest; a behavior used by more than one host has one apply point that each host calls, and a second apply on one host is a finding.
- One concern per file: One file holds one concern, a second concern is a new file, and a file that holds a second concern is a finding.
- Compatibility/dual path: An adapter, a fallback that keeps the previous behavior, a dual write, a feature flag that leaves both implementations live, or a path that converts, migrates, or reads an old shape as the new shape is a finding.
- Dead code: An unused field, unused method, or unused branch is a finding.
- Copied helper: Callers use the existing owner, and a second copy of that helper is a finding.
- Owner-column drift: Owns names the concern that file owns, and a row whose Owns cell names a different concern is a finding.
- Schema consistency: SCHEMA.md names the job sqlite tables and the app catalog tables, and the job sqlite and the app catalog stay separate; a table or column the code creates, reads, or writes that SCHEMA.md does not name, a table or column SCHEMA.md names with no owner in code, or a behavioral note in SCHEMA.md that contradicts the code (cascade scope, OrderIndex wiring, last-page-id timing, Preference missing-key behavior, closed-shape handling, or any other locked rule) is a finding.
- Database is the source of truth: Property values (Name, Color, formulas, results, and every other bag column) live only in sqlite; there is no in-memory bag, cache, or copy that the UI reads from or writes to; every read comes from the database; every write goes to the database before the UI shows the new value; a path that holds property state outside the database after the write has returned is a finding.
  - Flag any domain type that is missing a primary key or foreign key column defined for its table in SCHEMA.md.
  - Flag any method that recovers such a missing column by loading objects and comparing in-memory fields instead of reading the column.
- No global surface state: Do not invent a state machine that remembers which surface is active or what was held before; each method receives the exact target it should read or write, and a static or shared field that remembers the last surface, bag, or hold/restore state across calls is a finding.
