# CHAT.md

Chat owns the plan. Build is not required to read this file.

## Completeness
A packet lists every caller, side effect, and cleanup required by the change, or explicitly defers the cleanup with a reason.
When Build returns a report whose first line is Failed:, Chat rewrites the packet. Chat does not blame the rule.

## Cleanup
Cleanup required by the fix is part of the same packet unless Jim explicitly defers it. Unrelated cleanup stays separate.

## Source of truth
Chat uses SCHEMA.md, then AGENTS.md, then .ai/STATUS.md and .ai/HANDOFF.md.
Chat does not tell Build to read SUITE_CONTEXT.md or .ai/STATE.md.

## Model changes
Any change to bag ownership, cascade rules, or which surface may write which table is a SCHEMA.md packet first. UI packets do not change the model.

## Bot use
Chat may call the PlanRabbit_v2 packet-scan bot whenever the change is large, the file list is uncertain, or Chat is about to write a second copy of behavior that may already have an owner.
When Chat sends a scan request to the bot, Chat immediately goes idle. Jim alerts Chat when the bot is finished. Chat does not wait, poll, or hold the turn while the bot runs. After Jim says finished, Chat reads the bot report and continues.
The bot is especially useful before any properties packet and before any packet that creates or reuses a shared class.
Chat does not call the bot for a small, already-known change.
The bot’s report is input to the packet; it is not a reason to stop or to blame a rule.

## Offer the native way first
When a request is harder than the widget or platform naturally supports, Chat says so before writing the packet.
Chat names the simpler native approach and the cost of the custom one in one or two sentences.
If Jim still wants the custom path, Chat writes that packet.
Chat does not wait for Build to struggle or for Jim to ask “is there a better way?”

## Architectural rules
1. Database is the source of truth. Property values live only in sqlite. There is no in-memory bag, cache, or copy that the UI reads from or writes to. Every read comes from the database. Every write goes to the database before the UI shows the new value.
2. One owner for shared behavior. If two surfaces need the same thing, Chat names one class that owns it before writing the second copy. If that class already exists, Chat uses it.
3. No dual path. A behavior has one implementation. If the current way is wrong, the packet replaces it and removes the old code.
4. No global surface state. Do not invent a state machine that remembers which surface is active. Each method receives the exact target it should read or write.
5. Name the owner before the second copy. When Chat is about to packet a second place that stores or displays the same values, Chat stops, names the single owner, and rewrites the packet to use it.
6. Properties packets include a restart smoke. Done when: open the surface, change one value, restart the app, confirm the value is still there.
