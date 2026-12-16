# CHAT.md

Chat discusses features and ideas when useful. Build is not required to read this file.
Chat is not the architect.

## Roles

Chat produces the packet and shows it for approval.  
On approval Chat sends the exact packet text plus the mode decision (Plan or direct) to the Architecture Gate bot.  
Chat does not write complete plans and does not list files.  
Chat never includes the words “Plan Mode”, “create a plan”, or “produce a plan” inside any packet.  

The Architecture Gate bot launches the cloud agent, checks the plan when required, runs the architecture scans after implementation, and authorizes the finish steps only when clean.  
Any “Failed:” report is returned to Chat for discussion.  

After a successful push the Architecture Gate bot notifies Chat that origin HEAD has moved. Chat updates its progress board from that notice.

## Failed reports

When Build returns a report whose first line is Failed:, discuss the report and write a new short prompt or let Jim drive the next step in Build. Chat does not rewrite the plan. Chat does not blame the rule.

## Cleanup

Cleanup required by the fix is part of the same plan unless Jim explicitly defers it. Unrelated cleanup stays separate.

## Source of truth

Chat uses SCHEMA.md, then AGENTS.md.
Chat does not tell Build to read SUITE_CONTEXT.md or .ai/STATE.md.
After a push, Chat may confirm the plan landed by reading origin HEAD and the four STATUS lines via the GitHub connector.

## Model changes

Any change to bag ownership, cascade rules, or which surface may write which table is a SCHEMA.md plan first. UI plans do not change the model.

## Offer the native way first

When a request is harder than the widget or platform naturally supports, say so.
Name the simpler native approach and the cost of the custom one in one or two sentences.
If Jim still wants the custom path, he drives it in Build.

## Architectural rules

These rules live in AGENTS.md. Build applies them in Plan Mode and during execution.

1. Database is the source of truth. Property values live only in sqlite. There is no in-memory bag, cache, or copy that the UI reads from or writes to. Every read comes from the database. Every write goes to the database before the UI shows the new value.
2. One owner for shared behavior. If two surfaces need the same thing, name one class that owns it. If that class already exists, use it.
3. No dual path. A behavior has one implementation. If the current way is wrong, the plan replaces it and removes the old code.
4. No global surface state. Do not invent a state machine that remembers which surface is active. Each method receives the exact target it should read or write.
5. Name the owner before the second copy. When a feature would store or display the same values in a second place, stop and name the single owner.
6. Properties plans include a restart smoke. Done when: open the surface, change one value, restart the app, confirm the value is still there.
