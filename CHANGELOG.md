# Changelog

All notable changes to BoardX are listed here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [0.6.0] - 2026-12-15

### Added
- Boards now have members with a level: Viewer (read and comment), Contributor (also create, edit, move, delete, plan sprints and log time) or Manager (also manage the board). People only see the boards they belong to, in the board lists, My work, Requirements, Triage, Release notes, the support dashboard, the Support form, sprints, comments, files, time entries and item links (`/i/BX-42`). Admins see every board. Existing users became Contributors on every existing board.
- A person put on an item (assignee, associate, someone a private item is shared with) must be able to open its board. Notification emails, Telegram messages and daily due reminders skip people who can't.

- The Boards page manages who is on a board. Open a board and use the new Access section: pick the default level, choose whether new accounts join automatically, change anyone's level, add several people at once (search, select all shown) and remove someone. Removing a member hands their items to a person who stays on the board, takes them off the board's associates and shares, and leaves their private items hidden until they are added back. A board needs at least one manager (admins can override).
- Product managers can now create boards (the new `CreateBoards` permission). The creator becomes its Manager and sees and manages only boards where they are Manager. Labels and the other global settings stay with admins.
- A person who is on no board gets a clear message on the Board page, with a link to create one when their role allows it.

### Changed
- An item and everything under it now live on one board. A child must be on its parent's board and a blocker on the same board as the item it blocks. In the item panel the board follows the parent (a child can't change board on its own), the parent and blocker pickers only list items from the item's board, and changing the board of a top item moves its whole tree: every item gets a new key there, leaves its sprint, and blocking links that would cross boards are removed. Everything is logged in the activity list.
- Upgrade: items that already sat on a different board than their parent move to the parent's board with a new key (for example `APP-1` becomes `BX-15`), and blocking links between boards are removed. This is the first step towards per-board access; board membership data is created for every user on every board (as Contributor) but not enforced yet.

## [0.5.0] - 2026-12-15

First public release. The app itself is unchanged since 0.4.2; this release adds the deployment documentation and a screenshot.

### Changed
- README: a screenshot of the board replaces "Screenshot coming soon".
- README: new "Deploying on a server" section (Docker Compose with Caddy for automatic HTTPS, an Nginx location block with WebSocket support, the `/health` check), backup and restore commands under "Your data", and an "Upgrading" section covering image tags, version pinning, the update steps and rolling back.

## [0.4.2] - 2026-12-14

### Changed
- Tour: the highlight now glides from one target to the next and the popover slides with it, instead of disappearing and reappearing. When a step has nothing to point at, the highlight fades out and the page dims evenly. People who ask their system for reduced motion get the old instant change.

### Fixed
- Board bulk-action bar: on a phone in Persian the selected count wrapped onto two lines. The count stays on one line and the links wrap as whole items.
- Light theme: accent text (indigo, amber, emerald, red, rose and the other coloured text shades) was too pale on the light theme, for example the selected period on the support dashboard and the "20 d" figure. Those shades now switch to darker ones in the light theme, app-wide, and darken on hover.
- Persian: "Dismiss" and "Last 30 days" were untranslated, durations on the Time page wrapped onto two lines, and the release notes list put its bullets on the opposite side from the text.

## [0.4.1] - 2026-12-14

### Fixed
- Tour: it crashed on phones as soon as a step highlighted something (the popover placement threw on screens narrower than about 376px, which ended the session). Placement now lives in `TourPlacement`, adapts its width to the screen and is tested, and on a phone the popover no longer covers the element it points at.

## [0.4.0] - 2026-12-14

### Added
- Release notes (`/releases`, in the sidebar for every role except support agents): pick a board (or all), a period (presets, a sprint's dates or your own From/To) and get the product items finished in it, grouped into "New and improved" and "Fixes" (bugs), with technical tasks under "Under the hood" when you include them. Shows a preview, copies the notes as Markdown, and can hide the item keys. An item counts from the last time it moved to Done; private items and archived boards are left out.
- Support dashboard (`/support/dashboard`, in the sidebar and linked from Support and Triage): open reports, longest wait, typical time to done (median, and the share finished within a week), reports filed and finished in the last 4, 8 or 12 weeks, open reports by age and by list, a weekly filed-versus-finished chart with a table view, and the ten reports waiting longest. Time to done runs from the report's creation to the last time it moved to Done. Everyone who sees support reports can open it, including support agents; private reports follow the usual sharing rules.
- Bulk actions on the board: a "Select" chip turns on selection mode (tick cards, "Select all shown", Clear, Done). A bar then offers Move to, Assign to, Set priority, Set sprint (when the board has an open sprint) and Add label for everything selected. Each item is checked as a single edit would be, so the ones that can't take the change (a list their type doesn't use, a private item for Assign, a sprint on another board, items you can't edit) are skipped, named with the reason, and the rest are still updated. Up to 100 items at once. Status moves roll up to parents and send the usual Review/Done notifications.
- Priority changes now appear in an item's activity log.
- Saved views: on the board, a "Views" button in the quick-filter row lists your saved views and saves the current filters (the chips, assignee, type, priority, discipline, label, search and grouping) under a name. Pick a view to apply it; saving under an existing name updates it; the button shows the name while the board matches a view. Views are private to you (up to 20, 40-character names) and follow you across boards. Parts of a view that no longer exist, such as a deleted label, are ignored.
- Role audit log: the Users page lists who created an account, changed someone's role or deleted an account, with the old and new role and the time (names are copied in, so the history survives renames and deletions). The first admin created or reset from environment variables shows as "System".
- Triage page (`/triage`, admins, members and product managers): support reports nobody has started on, high priority first and oldest first, each with its text, who filed it, its age and its file count. "Turn into product item" creates a product item under the report (the report's text under Problem, same priority and board), and "Close without work" finishes the report with a required reason kept as a comment. Either way the report leaves the queue, and the filer is told when it closes.
- Support follow-up: a support report shows how many of its work items are done (progress bar, no titles) in its panel for roles that can't see those items, and in the `/support` list. The person who filed a report sees it on My work and, when it reaches Review or Done, even by roll-up, gets an email (when email notifications are on) unless they made the change or the normal status email already reaches them.
- Attachments: attach files to an item's description, to comments, and to a support report as it is filed. Images, PDF, text, log, CSV, JSON and zip files up to 10 MB each (30 per item); images show as thumbnails. The file's content must match its type, and downloads follow the same role and private-item rules as the item. Only the person who attached a file removes it, and the item's activity records the change.
- Work log: a Time section in the item panel to log a period (day, from, to, optional note) against an item, with a running total. Only the author edits or deletes their entries. Support agents don't log time.
- Time page (`/time`, admins only): working time by person and period, with a person filter, From/To dates, quick presets (today, last 7 days, this month, last month in your calendar) and the entries behind the totals. Hours on private items count, but their titles stay hidden.

### Changed
- Deleting a user is now a soft delete: the account can no longer sign in and disappears from lists and pickers, but its comments, time entries, files, private items and history stay. A "Deleted accounts" list on the Users page has a Restore button (audited). The username stays reserved, the Time page still lists the person (marked deleted), and notifications skip deleted users. Items assigned to them are still handed to someone else when you delete.
- Phones: the board's Filters and Views sheets and the new menu are now real modal bottom sheets: the page dims (the header too), the sheet slides up and slides back down when it closes, and Escape closes it, and you can drag the handle down (a short drag snaps back, a long drag or a flick closes it). They share one `BottomSheet` component; wide screens keep the anchored popovers. Respects reduced-motion.
- Phones: the bottom bar is replaced by a round menu button that floats over the page. Tap it for a sheet with every page your role can reach (including Triage, Support dashboard, Release notes and Time, which had no link on a phone) and Logout; drag it anywhere and it settles against the nearest edge and is remembered on the device. It starts at the bottom start corner, opposite the add button. Pages now use the full height under the header.

### Fixed
- Users: deleting a user no longer deletes the items assigned to them. The delete dialog asks who takes the items over (required when there are any) and the move is logged on each item.
- Users: the last admin can no longer lose the Admin role or be deleted, and you can't delete your own account. The rules now live in the server (the first admin was already protected in the page). Deleting a user asks for confirmation and says how many assigned items go with the account.
- My work: "Since your last visit" was always empty because the page marked the visit as seen during prerender, before the live page loaded.

## [0.3.0] - 2026-12-13

### Added
- Support report: a new top-level item type, like a business requirement, that can have product items under it.
- Two new board lists: Discovery (business, support and product items) and Testing (product items and technical tasks). New business, support and product items start in Discovery.
- A type filter hides the board lists that type doesn't use, and dragging a card dims the lists it can't go to.
- Support page (`/support`): a form for filing support reports with the standard sections (what happened, steps to reproduce, impact, who reported it), plus a searchable list of reports with their status and how many of their items are done. Open to everyone who can file reports; support agents get it in the phone bar too.
- Roles and permissions: besides Admin and Member there are now Product manager, Developer and Support agent. Each role decides which item types a user can see, create, edit and delete, and which pages (Requirements, Sprints, Docs, Boards, Users, Settings) they can open. A Support agent sees and files support reports only. The Users page describes each role.

### Changed
- The board scrolls sideways when there are more lists than fit, with a slim themed scrollbar. On phones the header is two tidy rows, the quick filters scroll in one line, the list tabs scroll with the selected one brought into view, and Filters opens as a bottom sheet.
- Moving an item to a type that doesn't use its current list moves it to the closest one.
- Role changes apply on the next request, without signing in again. Opening a page your role can't use now returns you to My work instead of the login form.
- Docs is now open to Product managers as well as Admins.

## [0.2.0] - 2026-12-13

### Added
- Item panel opens in place on every page with a slide animation; click outside to close.
- Profile card in a new top header: avatar picker (20 pictures), language, calendar and theme switches, tour replay and logout.
- Clickable summary tiles on My work, a redesigned Sprints page with inline estimates, and a filter popover on the board.
- New logo and favicon; collapsed sidebar icons show tooltips.
- Requirements page: a tree of business requirements, product items and technical tasks with progress bars.
- Sprint report with committed and finished points and a burndown chart.
- Coloured labels (managed on the Boards page), label filter and search, and blocked-by links with a red Blocked marker on cards.
- GitLab and HamGit integration: a per-board webhook links merge requests that mention an item key, moves the item to Review when one opens and to Done when it merges, and shows pipeline status. `/i/BX-42` short links open an item.
- Keyboard shortcuts: `c` create, `/` search, `g` then `m`/`b`/`s`/`r`/`d` to move between pages, `?` for the list.
- Optional morning reminders for items due tomorrow or overdue, sent through Telegram or email.
- Optional sprints per board: plan them by moving items from the backlog, start one, and close it, sending unfinished items to the next sprint or back to the backlog. Closed sprints keep their committed and finished points.
- Optional story points (1, 2, 3, 5, 8) on technical tasks and childless product items, with a tooltip explaining them.
- Board switcher for Active sprint / Backlog / All work, soft work-in-progress limits per column, and grouping cards by assignee, parent or priority.
- Active sprint progress on My work.
- Multiple boards, each with its own key prefix; admins manage them on the new Boards page.
- Item types: Business requirement, Product item and Technical task, linked parent to child, with a template per type.
- Automatic status roll-up: a parent follows its children (In Progress once any starts, Review when all reach Review or Done; Business and Product items stop at Review for a person to confirm).
- Short item keys such as `BX-42`, shown on cards and searchable.
- Activity log on each item, including automatic status changes.
- Discipline and bug flag on technical tasks; a warning before marking a product item Done with unchecked acceptance criteria.
- My work home page (`/`): your items by status, requirements with child progress, due soon and overdue, mentions, and changes by others since your last visit. The board moved to `/board`.
- Items open in a side panel (wide view for long specs) with comments; `@username` mentions are suggested while typing and listed on My work.
- Light theme, chosen per user in the profile card alongside language and calendar.
- Quieter cards: priority only when High, a date only when due within 3 days.
- Quick filters on the board: Mine, Bugs, Due soon or overdue, discipline, and Clear filters.
- First-login tour that shows the main screens without changing anything; replay it from the profile card.

### Changed
- The Preferences page is gone; its settings live in the profile card.
- Light theme has real contrast: grey page, white cards, visible borders. Sidebar and header are white.
- Boards page redesigned as cards with an edit dialog.
- Content now grows to fill the page when the sidebar collapses.

## [0.1.0] - 2026-12-13

### Added
- First open-source version of BoardX: Kanban board, private tasks, Docs (Markdown/PDF), Telegram/email notifications and backups.
- Docker image configured through `BOARDX_*` environment variables, with the admin account created on first start.
- English and Persian languages, with right-to-left layout.
- Gregorian and Jalali calendars, chosen separately from the language, set per user on the Preferences page.

### Fixed
- Daily backup failing on Windows because the temporary backup file stayed locked.
