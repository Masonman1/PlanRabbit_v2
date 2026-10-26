# Plan Workbench v2

Offline Windows app (.NET 8, WPF). Start-over. No files copied from the previous tree.

SUITE_CONTEXT.md wins over any other file when they disagree.

The atomic outline of concerns, files, and behaviors is outline.csv. That file is the source for gesture-level and property-level detail. This file does not repeat those rows.

Working page is a 200 DPI TIFF. Zoom is a transform of pixels already in memory.
A Geometry section is the stored stroke. The instance owns the bag.
Copy once at instance create. No live template push.
100% offline. Stack: CommunityToolkit.Mvvm 8.4.2, Microsoft.Data.Sqlite 10.0.12, Dapper 2.1.86, SixLabors.ImageSharp 3.1.12.

The job schema is SCHEMA.md.

New sheet UI goes in its own file. One concern per file.
