# PlanRabbit

Offline WPF construction takeoff workbench.

## Status
Active development. Geometry-only path.

Current: Properties dialog is the sole editor for tool and instance bags. Evaluate-on-read. Existing catalogs discarded (no migration).

## Architecture
- Working page is a 200 DPI TIFF. Zoom is a transform of pixels already in memory.
- SQLite is the source of truth. Property values are never cached in memory.
- Formulas and primitives are evaluated on read.
- One owner for shared behavior. No dual paths.
- No global surface state. Each method receives its target.

## Stack
.NET 9, WPF, SQLite, CommunityToolkit.Mvvm, Dapper, Microsoft.Data.Sqlite, SixLabors.ImageSharp, PdfPig, PDFtoImage.

## Development process
PlanRabbit is built with a strict three-role Grok process:

- **Grok Chat** discusses features and architectural constraints, then writes short prompts. It does not edit the tree.
- **Grok Build** (desktop, plan mode) explores the current tree, produces the complete plan, and executes the approved plan.
- **Grok Bot** is used only for targeted scans that shape a feature discussion. After a scan is sent, Chat waits for the result before writing the next prompt.

Source of truth is SCHEMA.md, then AGENTS.md. After each push, Grok Chat confirms origin HEAD and the four STATUS lines before the next prompt is written.

Core contracts: [SCHEMA.md](SCHEMA.md) (data model) and [AGENTS.md](AGENTS.md) (plan rules).
