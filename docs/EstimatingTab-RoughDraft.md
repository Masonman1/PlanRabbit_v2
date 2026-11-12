# Estimating Tab – Rough Draft
Locked 2026-11-12

## Working surface
- Left pane: filter controls (upper) + flat multi-select list of instances (lower).
  Columns include visible Instance Id, has-assembly badge/flag, quantity, total cost, and other scan columns.
  Select-all checkbox. Optional drop zone on the header for “attach to all filtered.”
  Quick filters: Has assembly / Missing assembly.
- Middle pane: assembly and item palette. Drag from here onto selected instances (or the all-filtered zone).
- Right pane: editable detail for the selected instance (properties, attached assemblies, items, math).
- Bulk attach: multi-select + drag, select-all, or drop-on-header. Single write against the filtered set.
- Property Replacer dialog: pick a property, grid of instances + current values, multi-select, replace. Pushes via the item-template live-push rule where applicable.
- Keyboard: Ctrl+A, Delete to remove, Ctrl+Z.
- Light organizational folders (5–6) are acceptable; total node count matters more than depth.

## Review surface
- On-screen hierarchical viewer (PlanSwift-style columns, read-only) for final visual scan.
- Same Instance Id visible so a number noted in the viewer matches instantly on the working list.
- Independent of the working surface. Not editable, no drag-drop.

## Assembly / item model (already locked in schema)
- Create item templates first, then build assembly templates from them.
- Attaching an assembly copies it onto the instance.
- Item-template changes are the one live push (job-level price override updates every use in the job).
- Instance and assembly bags are copies.
- Optional “used items in this job” list with current price + override that pushes to the whole job.

## Non-goals
- No commercial hierarchical grid required for v1.
- No embedded Excel.
- Pages panel stays the existing TreeView.
