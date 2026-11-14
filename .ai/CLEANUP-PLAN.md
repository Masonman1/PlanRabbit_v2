# Cleanup plan

Results go in .ai/CLEANUP-REPORT.md.

The free Roslyn path (Roslynator + built-in IDE analyzers) is the metrics source.

## Locked scans

### Cross-host behavior

Page tree, the custom-tool panel, and Templates host the shared tree. The editor and the raster process host ingest. A behavior used by more than one host has one apply point. Each host calls it. A second apply on one host is a finding.

### One concern per file

One file holds one concern. A second concern is a new file. A file that holds a second concern is a finding.

### Compatibility/dual path

The behavior is the current one. An adapter, a fallback that keeps the previous behavior, a dual write, or a feature flag that leaves both implementations live is a finding. A path that converts, migrates, or reads an old shape as the new shape is a finding.

### Dead code

An unused field, unused method, or unused branch is a finding.

### Copied helper

Callers use the existing owner. A second copy of that helper is a finding.

### Owner-column drift

Owns names the concern that file owns. A row whose Owns cell names a different concern is a finding.

### Schema consistency

SCHEMA.md names the job sqlite tables and the app catalog tables. The job sqlite and the app catalog stay separate. A table or column the code creates, reads, or writes that SCHEMA.md does not name is a finding. A table or column SCHEMA.md names with no owner in code is a finding.
