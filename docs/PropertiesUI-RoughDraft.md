# Properties UI and Model – Rough Draft
Locked 2026-11-12

## Properties UI
- Form: small dialog shown on tool launch or quick edit. Only the user-chosen common properties.
- Advanced: hidden main ribbon tab. Property grid + right-panel editor (formula, units, list/database link, form-visibility flags). Splitter; panel collapses when unused.
- Form builder: hidden main ribbon tab. User customizes which properties appear on the Form and their order. Easy return.
- Input view: flat Name/Value/Units grid, available only for assemblies and items (includes child-item properties). Not used for simple tool instances.
- Easy return: from Advanced or Form builder, a clear action hides the tab, restores the previous ribbon context, and returns to the armed tool with changes applied.
- Hidden tabs are main ribbon tabs (not sub-tabs) so the ribbon can show the correct commands while they are active.

## Property model
- Property definitions (PropertyKey + Definition) live once in the app catalog.
- Values live in bags (template, instance, assembly, item). Bags store only used keys and overrides.
- No sealed/locked estimating engine. Any property can be added, hidden, renamed, or given a formula.
- Visibility and Form layout are data owned by the template (or a layout record).
- Reports and proposals filter on ordinary Boolean properties (Include on Proposal, Is Alternate?, Subtract From Base Bid?, etc.).
- Job-specific prices live in the JobPrice table, not as dozens of placeholder properties.
- Item-template changes are the one live push; everything else copies.
- Waterproofing-oriented defaults can ship and remain fully editable/removable. Other trades can replace them.

## Minimal set for scaffolding
- Name (text)
- Color (color)
- Takeoff / Qty (number)
- Include on Proposal (bool)
- Is Alternate? (bool)

These are enough to exercise Form, Advanced, Form builder, and the return paths with real data.

## Build order
1. Scaffolding: Form dialog shell + hidden Advanced ribbon tab + hidden Form builder ribbon tab + return paths.
2. Wire the minimal property set so click-through shows live values.
3. Later: full waterproofing formulas, price table integration, Input view details, richer Form builder.

## Non-goals for scaffolding
- No full formula engine yet.
- No PlanSwift-style three-button dialog.
- No embedded form-builder modal.
- No recreation of unused price-holder properties.
