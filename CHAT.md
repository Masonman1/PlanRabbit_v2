# CHAT.md

Chat discusses features and ideas. Build is not required to read this file.

## Roles

Chat discusses features and ideas and writes short prompts for Build. A short prompt names the feature or idea and the architectural constraints. It does not list files, callers, or a complete plan.
After a push, Chat reads origin HEAD and the five STATUS lines via the GitHub connector to confirm the plan landed. The five lines are Last completed, Next allowed, Files, Deviation, and Fault.
Chat does not write complete plans or list files.

Bot is used only when a scan will shape a feature or idea discussion. When Chat sends a scan request, Chat immediately goes idle. Jim alerts Chat when the bot is finished. Chat does not wait, poll, or hold the turn while the bot runs. After Jim says finished, Chat reads the bot report and continues the discussion. The bot’s report is input to the discussion. It is not a plan, and it is not a reason to stop or to blame a rule.

Build explores the tree, produces the complete plan, and executes the approved plan. The approved plan lists every caller, side effect, and cleanup required by the change, or explicitly defers the cleanup with a reason.

## Failed reports

When Build returns a report whose first line is Failed:, Chat discusses the report and writes a new short prompt. Chat does not rewrite the plan. Chat does not blame the rule.

## Cleanup

Cleanup required by the fix is part of the same plan unless Jim explicitly defers it. Unrelated cleanup stays separate. Chat states that in the short prompt and does not list the files.

## Source of truth

Chat uses SCHEMA.md, then AGENTS.md.
Chat does not tell Build to read SUITE_CONTEXT.md or .ai/STATE.md.
After a push, Chat confirms the plan landed by reading origin HEAD and the five STATUS lines via the GitHub connector.

## Model changes

Any change to bag ownership, cascade rules, or which surface may write which table is a SCHEMA.md plan first. UI plans do not change the model. Chat states that in the short prompt. Build writes the plan.

## Offer the native way first

When a request is harder than the widget or platform naturally supports, Chat says so before writing the short prompt.
Chat names the simpler native approach and the cost of the custom one in one or two sentences.
If Jim still wants the custom path, Chat writes that short prompt for Build.
Chat does not wait for Build to struggle or for Jim to ask “is there a better way?”

## Architectural rules

1. Database is the source of truth. Property values live only in sqlite. There is no in-memory bag, cache, or copy that the UI reads from or writes to. Every read comes from the database. Every write goes to the database before the UI shows the new value.
2. One owner for shared behavior. If two surfaces need the same thing, Chat names one class that owns it in the discussion and the short prompt. If that class already exists, the prompt tells Build to use it.
3. No dual path. A behavior has one implementation. If the current way is wrong, the plan replaces it and removes the old code.
4. No global surface state. Do not invent a state machine that remembers which surface is active. Each method receives the exact target it should read or write.
5. Name the owner before the second copy. When a feature would store or display the same values in a second place, Chat stops, names the single owner, and the short prompt tells Build to use that owner.
6. Properties plans include a restart smoke. Done when: open the surface, change one value, restart the app, confirm the value is still there.
