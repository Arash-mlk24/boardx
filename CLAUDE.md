# BoardX — Claude Code Context

## Project overview
Blazor Web App (.NET 10, Interactive Server mode) implementing a lightweight Kanban board.
SQLite database via EF Core 9. No JavaScript frameworks — all interactivity is Blazor Server SignalR. The one exception is the EasyMDE markdown editor (CDN) wrapped by `Components/Shared/MarkdownEditor.razor` + `wwwroot/markdown-editor.js`. Small plain-JS helpers (`tour.js`, `shortcuts.js`, `menu-bubble.js`, `sheet-swipe.js`) only measure, read input or move the phone menu button; behaviour stays in Blazor.

## Stack
| Layer | Technology |
|-------|-----------|
| UI | Blazor Server (Interactive Server render mode) |
| Styling | Tailwind CSS v3 via CDN (loaded in `App.razor`) |
| ORM | EF Core 9 + `Microsoft.EntityFrameworkCore.Sqlite` |
| DB | SQLite (`boardx.db`, schema applied at startup via `Database.Migrate()`; add a migration with `dotnet ef migrations add <Name>` for every model change) |
| DI | `IDbContextFactory<AppDbContext>` (thread-safe for Blazor circuits) |

## Key files
| File | Purpose |
|------|---------|
| `Models/User.cs` | User entity (Id, Name, Username, PasswordHash) |
| `Models/KanbanTask.cs` | Task entity (Id, Title, Description, Status, EstimatedDeliveryDate, UserId, Documents [many-to-many]) |
| `Models/TaskShare.cs` | Per-user share of a private task (`TaskPermission` View/Edit). `KanbanTask.IsPrivate/OwnerId/Shares` plus `CanView/CanEdit/CanManage(userId)` hold the access rules |
| `Models/Board.cs` | A board (Name, unique `KeyPrefix`, `NextNumber`, IsArchived). Items belong to one board; keys are `{KeyPrefix}-{Number}` |
| `Models/BoardMember.cs` / `Helpers/BoardAccess.cs` / `Helpers/AccessContext.cs` / `Services/AccessLoader.cs` / `Helpers/HierarchyRules.cs` | Per-board membership, enforced in the service (managed on the Boards page by `BoardAdminService`: add/remove/level, default level, auto-join). `BoardMember` is (board, user, `BoardLevel` Viewer/Contributor/Manager, stored as a number, new levels appended); `Board.DefaultLevel` is preselected when adding people and `Board.AutoJoinNewUsers` adds new accounts (`UserAdminService.CreateAsync`). `BoardAccess.Can(role, level, permission)` is the pure rule (admins pass everywhere, others need a level that allows it). `AccessContext` is the actor's role plus level per board (admins are Manager everywhere); `AccessLoader.LoadAsync(db, userId)` builds it from the database (a deleted user gets no boards) and `OnVisibleBoards(access)` filters task, sprint and board queries. `KanbanService.GetAccessAsync` hands it to pages, which only use it to show or hide controls. `HierarchyRules` holds the same-board rule. The migration made every existing user a Contributor on every existing board |
| `BoardX.Tests/TestDb.cs` | In-memory SQLite database with the real migrations applied and a `KanbanService` on top, for tests that need the schema (see `BoardHierarchyServiceTests`). Prefer pure helpers where possible |
| `Models/WorkItemType.cs` | `WorkItemType` (Business and Support are top-level, Product sits under either, Technical under Product) and `Discipline` |
| `Models/TaskActivity.cs` | Per-item activity log; `UserId` null = automatic (roll-up). `ActivityKinds` holds the kind constants |
| `Helpers/StatusRollup.cs` | Pure roll-up rule (`Compute`, works on list stages) and parent/child type mapping (`ParentTypesFor`, `ChildTypeFor`) — keep roll-up logic here so it stays unit-testable |
| `Helpers/BoardLists.cs` | The board's six lists in display order (Discovery, To Do, In Progress, Review, Testing, Done), which types use each (`Supports`, `For`), each list's stage, the list a new item starts in and `Nearest` for items whose list doesn't apply to their type |
| `Helpers/WorkItemLabels.cs` | Type/activity display text (also the translation keys) and the fixed per-type description templates |
| `Components/Pages/Boards.razor` / `Services/BoardAdminService.cs` / `Helpers/BoardMemberRules.cs` | `/boards` (policy `CreateBoards`: admins and product managers). Create, rename and archive boards, set WIP limits (`Board.WipLimits`, e.g. `InProgress=3`), default level, auto-join and members. A board is changed only by its Manager (`AccessContext.CanManageBoard` = `CreateBoards` role permission + Manager level; admins everywhere); a new board makes its creator Manager (`KanbanService.SaveBoardAsync(board, actorId)`). `BoardAdminService` (members, addable people, set level, removal impact, `RemoveMemberAsync` with handover) rechecks the actor on every call; admins are never listed or counted as members. `BoardMemberRules` holds the pure last-manager and handover rules. The Labels section is admin-only (`ManageBoards`) |
| `Models/Sprint.cs` / `Helpers/SprintRules.cs` | Sprints (Planned/Active/Closed, points snapshot at close) and their pure rules: point scale, eligibility, default dates, WIP parsing |
| `Helpers/ReportFollowUp.cs` | Who is told when a support report reaches Review/Done (`ShouldNotifyFiler`: the filer = author of the `Created` activity, skipped when they made the change or the normal status email already reaches them) and progress percent. `KanbanService.RollUpAndNotifyAsync` announces roll-up finishes; `NotifierService.NotifyReportFilerAsync` sends the email (email strategy only) |
| `Services/UserAdminService.cs` / `Models/UserAuditEntry.cs` / `Helpers/UserRules.cs` | The only place that creates, edits or deletes users (needs `ManageUsers`, re-checked from the database). Role changes, creations and deletions write a `UserAuditEntry` (copied names, no foreign keys, shown on the Users page); `UserRules` refuses demoting/deleting the first admin or the last admin and self-deletion. Deleting a user is a soft delete (`User.DeletedAt`, `IsDeleted`): the account can't sign in (login lookup and the cookie check filter it), is hidden from `GetUsersAsync` (pass `includeDeleted: true` for history such as the Time page), pickers, assignee/associate/share lookups and notifications, but its comments, time entries, files and private items stay and the username stays reserved. The items assigned to them go to a user chosen in the dialog (`UserRules.ReassignError`, logged per item). `RestoreAsync`/`GetDeletedAsync` back the "Deleted accounts" list; audit kinds include `Restored`. Always filter `DeletedAt == null` when a new query picks users |
| `Models/SavedView.cs` / `Helpers/BoardFilter.cs` / `Services/SavedViewService.cs` | Per-user named board filters. `BoardFilter` is the record of everything the filter panel, chips and grouping set (type/priority/discipline hold enum value + 1, 0 = any); stored as JSON in `SavedView.Filters`, tolerant of unknown fields, and `Sanitized` drops ids that no longer exist. The service only touches the acting user's rows; names are unique per user ignoring case (`NOCASE`), max 20 per user. `Home.razor` builds the current filter (`CurrentFilter`) and applies a view (`ApplyView`); sprint view and board are not part of a view |
| `Helpers/BulkRules.cs` / `KanbanService.BulkUpdateAsync` | Bulk actions on the board (`Home.razor` selection mode and action bar). One change (status, assignee, priority, sprint or add label) applies to up to 100 selected items. `BulkRules.SkipReason` is the pure per-item rule; the service re-checks `CanView/CanEdit(role)` for every item, skips and reports the ones that can't take it, logs per item, then rolls up parents and sends Review/Done notifications once. Returns `BulkResult` (updated, skipped with reasons) |
| `Components/Pages/SupportDashboard.razor` / `Helpers/SupportMetrics.cs` | `/support/dashboard` (policy `ViewSupportDashboard`, every role that sees support reports): `KanbanService.GetSupportDashboardAsync` loads the viewer's visible support reports with their `Created` and last `Status → Done` activity times and `SupportMetrics.Build` (pure) computes open counts by stage, age buckets, per-week filed/finished over 4, 8 or 12 weeks, median time to done and the longest-waiting list. A report is open until Done (Review still counts) |
| `Components/Pages/ReleaseNotesPage.razor` / `Helpers/ReleaseNotes.cs` | `/releases` (policy `ViewReleaseNotes`: every role except support agent): `KanbanService.GetFinishedItemsAsync` returns the Product and Technical items whose last move to Done falls in the chosen local days (never private items or archived boards, viewable types only); `ReleaseNotes.Sections` groups them (New and improved / Fixes by `IsBug` / Under the hood for technical, which is opt-in) and `ToMarkdown` writes the escaped Markdown that the page previews and copies (plain inline `onclick` + `navigator.clipboard`, no JS file) |
| `Components/Pages/Triage.razor` / `Helpers/TriageRules.cs` | `/triage` (policy `TriageSupport`: admin, member, product manager): the queue of support reports in a not-started list with no children (`TriageRules.NeedsTriage`), ordered high priority first then oldest. `KanbanService.TurnIntoProductItemAsync` makes a Product child (report text under Problem, via `CreateTaskAsync`); `CloseReportAsync` marks it Done with a required reason comment |
| `Components/Pages/Support.razor` | `/support` (policy `CreateSupport`): structured form that files a Support report (description composed with the template headings, starts in Discovery, assigned to the filer) and a list of visible reports that open in the item panel |
| `Models/WorkLog.cs` / `Helpers/WorkLogRules.cs` / `Services/WorkLogService.cs` | Time entries per item: wall-clock `StartedAt`/`EndedAt` within one day (no time zone), a note, the author. `WorkLogRules` holds validation, minutes, formatting and per-person totals. The service checks `LogTime` and `CanEdit(user, role)`; only the author changes an entry |
| `Models/Attachment.cs` / `Services/AttachmentService.cs` | Files on an item (`CommentId` null) or a comment; bytes in `AttachmentBlob`. `AttachmentTypes` is the allow-list (png/jpg/gif/webp/pdf/txt/log/md/csv/json/zip, 10 MB, 30 per item) and sniffs content. Item files need `CanEdit`, comment files only their author; removal is by the uploader. `GET /attachments/{id}` re-checks `CanView(role)`, shows only raster images inline, forces download otherwise, and sends `nosniff` plus a locked-down CSP. Never accept svg/html |
| `Components/Shared/FilePicker.razor` / `AttachmentList.razor` / `PendingFileList.razor` | Picker (reads files into memory, validates), saved-file thumbnails/chips, and the pending list used before a comment or report exists |
| `Components/Pages/TimeReport.razor` | `/time` (policy `ViewTimeReport`, admins only): filter by person and From/To, presets follow the user's calendar, per-person totals and entries; private items show only their key |
| `Components/Pages/Requirements.razor` | `/requirements`: Business → Product → Technical tree with leaf-based progress; private children count but stay unnamed |
| `Components/Pages/SprintReportPage.razor` | `/sprints/{id}/report`: committed/finished points and an SVG burndown (`SprintRules.BuildBurndown`, fed by the status activity log and `Sprint.ScopeItemIds`) |
| `Models/Label.cs` | Global coloured labels (`LabelColors` holds the fixed palette and full Tailwind class strings); managed on the Boards page |
| `Helpers/GitLabEvents.cs` / `Models/MergeRequestLink.cs` | Parses GitLab/HamGit webhook payloads, finds item keys, decides forward-only status moves; links are stored per item |
| `Helpers/DueReminders.cs` + `Services/DueReminderService.cs` | Daily (after 08:00) due-date reminders per assignee through the active notifier strategies; opt-in in Settings |
| `Components/Shared/Shortcuts.razor` + `wwwroot/shortcuts.js` | Keyboard shortcuts (c, /, g m/b/s/r/d, ?); the JS only reads keys |
| `Components/Pages/Sprints.razor` + `Shared/PlanRow.razor` | `/sprints?board=`: active sprint, two-pane planning (backlog \| sprint), close flow, closed-sprint list |
| `Helpers/RoleAccess.cs` / `Models/UserRole.cs` | The fixed role table: `Permission` (per type View/Create/Edit/Delete plus ViewRequirements, ViewSprints, ManageSprints, ManageDocs, ManageBoards, CreateBoards, ManageUsers, ManageSettings), built per role from another role with inclusions and exclusions. `RoleAccess.Can`, `TypesFor`, `RoleOf(claims)` |
| `Models/KanbanTaskStatus.cs` | Enum: ToDo, InProgress, Review, Done, Discovery, Testing. New values are appended (stored by name); board order lives in `BoardLists.All`, never in enum order |
| `Models/DocFolder.cs` | One-layer folder for Docs tab (Id, Name, Documents) |
| `Models/Document.cs` | Uploaded file metadata (Id, Title, FileName, ContentType `text/markdown`\|`application/pdf`, Size, FolderId, Tasks [many-to-many]); bytes live in the separate `DocumentBlob` (1:1) so list queries never load file data. `DocumentTypes` holds the allowed types, 10 MB limit and content sniffing |
| `Data/AppDbContext.cs` | EF Core context; seed data (blank `SystemSetting` row, "General" folder) in `OnModelCreating`; no users are seeded |
| `Services/KanbanService.cs` | All task DB operations (GetTasksAsync, UpdateTaskStatusAsync, CreateTaskAsync, UpdateTaskAsync, DeleteTaskAsync, GetUsersAsync, GetUserByUsernameAsync) |
| `Services/DocsService.cs` | All Docs-tab DB operations (GetFoldersAsync, GetAllDocumentsAsync, CreateFolderAsync, DeleteFolderAsync, CreateDocumentAsync, UpdateDocumentAsync, DeleteDocumentAsync) |
| `Program.cs` | DI wiring, `AddDbContextFactory`, `EnsureCreated` on startup, cookie auth setup, `/Account/Login` + `/Account/Logout` minimal API endpoints |
| `Components/Pages/Home.razor` | Board (`/board`): 4-column kanban, drag-and-drop, filters and quick-filter chips; `?board=` picks the board, `?item=` opens an item |
| `Components/Pages/MyWork.razor` | Home page (`/`): the signed-in user's items, requirements progress, due dates, mentions and changes since `User.LastSeenMyWorkAt` (`KanbanService.GetMyWorkAsync`) |
| `Models/TaskComment.cs` / `Helpers/Mentions.cs` | Item comments (markdown, author-only edit/delete, anyone who can view may comment) and `@username` parsing |
| `Components/Shared/Tour.razor` + `wwwroot/tour.js` + `Helpers/TourPlacement.cs` | First-login tour in `MainLayout`; steps target element ids; the JS only measures positions and `TourPlacement.Compute` (pure, tested for narrow and short screens; never use `Math.Clamp` with a max that can fall below its min) places the popover. `User.HasSeenTour` records completion |
| `Components/Pages/Docs.razor` | "Docs" tab: folders (one layer) containing uploaded `.md`/`.pdf` files (InputFile upload, rename, delete, search). Markdown renders inline; PDFs open/download via `GET /files/{id}`. Admin only |
| `Components/Shared/MarkdownEditor.razor` | EasyMDE wrapper used for the task description (markdown); task cards show it as plain text via `MarkdownHelper.ToPlainText` |
| `Helpers/MarkdownHelper.cs` | Markdig rendering with raw HTML disabled and `javascript:` links stripped — always use it instead of calling Markdig directly |
| `Components/Pages/Login.razor` | Static SSR login page (no interactive render mode) posting to `/Account/Login` |
| `Components/RedirectToLogin.razor` | Used by `Routes.razor`'s `AuthorizeRouteView.NotAuthorized` to force-navigate anonymous users to `/login` |
| `Components/Shared/TaskModal.razor` | Item side panel (add/edit, children, comments, activity); wide view for long specs |
| `Components/Shared/ConfirmDialog.razor` | Shared delete-confirmation modal, reused by task/folder/document deletion |
| `Components/App.razor` | Root HTML shell; loads Tailwind CDN, strips Bootstrap |
| `Components/Layout/AppHeader.razor` | Layout header: profile card (opens on hover/focus) with language, calendar and theme switches (each posts to `POST /Account/Preferences`), tour replay, logout, and the avatar picker modal. There is no preferences page |
| `Services/AvatarCatalog.cs` + `wwwroot/avatars/` | 20 selectable pictures `avatar-01`…`avatar-20` (png/webp/jpg/svg, first found wins; placeholders are svg). `User.Avatar` holds the id |
| `Components/Layout/MainLayout.razor` | Renders the collapsible `Sidebar` (+ `MenuBubble` on phones) + `@Body` when authenticated; bare `@Body` (no sidebar) when not, so `Login.razor` stays chrome-free |
| `Components/Shared/BottomSheet.razor` | Modal bottom sheet on phones (dimmed page, slide up/down in `app.css`, Escape and backdrop close, focus moves in, drag the handle down to dismiss via `sheet-swipe.js`, which only moves the element and reports the decision), anchored popover from `md` up (`PanelClass`, no dimming or animation). The parent owns `IsOpen` and sets it false from `OnClose`; the component keeps itself rendered for the slide-out. Put `sheet-host` on a stacking-context ancestor (board header, quick-filter row) so a CSS `:has()` rule lifts it above the app header while a sheet is open. Used by the board's Filters and Views and by `MenuBubble` |
| `Components/Layout/MenuBubble.razor` + `wwwroot/menu-bubble.js` | Phone navigation (replaces the old bottom bar): a round button, `#menu-bubble`, floating at `z-[43]`, that opens a bottom sheet of tiles for every page the role can reach (`AuthorizeView` per policy, mirroring `Sidebar`; add new pages to both) and Logout. The JS only drags it and docks it to the nearest edge (position in `localStorage`, applied through `--bubble-x/--bubble-y` on `<html>`; "start" flips in RTL) and suppresses the click that ends a drag. `.page-h` is the full height under the 3.5rem header |
| `Components/Layout/Sidebar.razor` | Collapsible nav rail (Board/Docs tabs, user name, logout) — pure-CSS collapse via a hidden checkbox + Tailwind `peer`/`peer-checked`, no JS |
| `wwwroot/app.css` | Blazor framework essentials only (error boundary, validation) |
| `Configuration/BoardXOptions.cs` | All runtime config, read from `BOARDX_*` env vars (admin credentials, org name, data path). Injected as a singleton; available in every component as `AppOptions` (`_Imports.razor`) |
| `Helpers/DateHelper.cs` / `Components/Shared/DatePicker.razor` | Calendar-aware date display and picking (Gregorian/Jalali) with localized month/day names |
| `Configuration/AdminBootstrapper.cs` | Creates the `IsBootstrapAdmin` user on first start from env vars; `BOARDX_ADMIN_RESET=true` resets its credentials |

## Architecture rules
- Always inject `IDbContextFactory<AppDbContext>` (not `AppDbContext` directly) to avoid Blazor circuit lifetime issues.
- `KanbanService` is registered as **Scoped** — one instance per Blazor circuit.
- Status is stored as a **string** column (`HasConversion<string>()`), not an integer, for readability.
- Seed data lives exclusively in `AppDbContext.OnModelCreating` via `HasData`.
- Schema is managed with EF migrations (`Migrations/`), applied on startup. Data-preserving SQL goes inside the migration (see `DocumentFiles`, which converted old written docs into `.md` files).

## Authentication
- Simple ASP.NET Core **cookie authentication** — not full ASP.NET Core Identity. No registration UI. Roles are fixed in code (see "Roles and permissions").
- No users are seeded. The first admin is created at startup from env vars (`BOARDX_ADMIN_*`, Phase 4) and flagged `User.IsBootstrapAdmin`, which cannot be deleted or demoted.
- `Components/Pages/Login.razor` is deliberately **static SSR** (no `@rendermode`) — it must not be interactive, because its plain `<form method="post" action="Account/Login">` needs a real HTTP POST/redirect to let `HttpContext.SignInAsync` write the auth cookie before any Blazor circuit exists.
- `Program.cs` defines `POST /Account/Login` (verifies via `PasswordHasher<User>.VerifyHashedPassword`, issues a cookie with `NameIdentifier`/`Name`/`DisplayName` claims) and `POST /Account/Logout` (`SignOutAsync`). Both use `.DisableAntiforgery()` — kept deliberately simple for this internal, lightweight tool rather than wiring Blazor's antiforgery token flow into hand-rolled minimal API endpoints.
- `Components/Routes.razor` uses `AuthorizeRouteView` with `RedirectToLogin` in its `NotAuthorized` fragment (matches the standard Blazor Web App auth template pattern) so any component with `@attribute [Authorize]` (e.g. `Home.razor`, `Docs.razor`) redirects anonymous users to `/login`.
- To display the current user or add more `[Authorize]`-gated pages, read the `DisplayName` claim via `<AuthorizeView>` (see `Components/Layout/Sidebar.razor`).

## Private tasks
- A private task is visible only to its owner (`OwnerId`) and users in `Shares`; admins get no special access. `KanbanService.GetTasksAsync(viewerId)` filters server-side — never load all tasks and filter in the UI.
- View share = read-only modal; Edit share = can edit fields and move status; only the owner can delete, toggle privacy, or change shares. Private tasks hide Assignee/Associated Users (assignee = owner) and never trigger notifications (`NotifierService` returns early).
- Every mutating `KanbanService` task method takes the acting `userId` and re-checks permissions.

## Languages and calendars
- UI languages: English (`en`) and Persian (`fa`, right-to-left). Calendars: Gregorian and Jalali. **Language and calendar are independent settings** — never derive one from the other.
- All user-visible text goes through `L["English text"]` (`IStringLocalizer<SharedResource>`, injected in `_Imports.razor`). The English text is the key; add the Persian translation to `Resources/SharedResource.fa.resx` for every new key. Enum display text uses the enum name (or `StatusLabels.For`) as key.
- Language comes from the ASP.NET culture cookie (set at login from `User.Language`, from the profile card in the header, or via the login-page switch); only the cookie provider is used, so the browser language never overrides `BOARDX_DEFAULT_LANGUAGE`. `AppCultures.Create` forces the Gregorian calendar on the culture so `fa` never silently changes date formatting.
- Calendar is a `Calendar` claim on the login cookie, cascaded as `CalendarType` from `Routes.razor`. Show dates only via `DateHelper.Format(date, Calendar)` and pick them with `DatePicker`; dates are stored unchanged regardless of calendar. Use `DateHelper.Digits` for numbers shown in Persian.
- Layout must work in both directions: use logical Tailwind classes (`ms-/me-/ps-/pe-/start-/end-/text-start/border-s`), never `ml-/mr-/pl-/pr-/left-/right-`; flip directional icons with `rtl:-scale-x-100`.

## Tabs, sidebar, and Docs
- Main pages: **My work** (`/`, `MyWork.razor`, the home page), **Board** (`/board`, `Home.razor`) and **Docs** (`/docs`, `Docs.razor`). Link to the board as `board?board=…`, never `?board=…` (that resolves to My work). Both are gated with `@attribute [Authorize]` and rendered inside `MainLayout`'s `Sidebar` + `@Body` when authenticated.
- `Sidebar.razor`'s collapse is pure CSS (checkbox + Tailwind `peer`/`peer-checked`, shrinking the `<aside>` width with `overflow-hidden` so labels clip rather than needing JS or an interactive rendermode) — this works regardless of whether the current page is static or `@rendermode InteractiveServer`, which matters because `Login.razor` must stay static SSR (see Authentication above).
- Docs are one layer deep: a `DocFolder` contains `Document`s directly — no nested folders. `Document.FolderId` cascades (`OnDelete(DeleteBehavior.Cascade)`), so deleting a folder deletes its documents.
- `KanbanTask.Documents` / `Document.Tasks` is an EF Core implicit many-to-many (no explicit join entity) — a task can link to any number of documents and vice versa. Because `ExecuteUpdateAsync`'s bulk SQL can't manage navigation collections, `KanbanService.CreateTaskAsync`/`UpdateTaskAsync` use a tracked-entity load + `SaveChangesAsync` pattern instead (unlike `UpdateTaskStatusAsync`, which still uses the bulk `ExecuteUpdateAsync` pattern since it only touches a scalar column).
- Document content is markdown, rendered via the `Markdig` NuGet package (`Markdig.Markdown.ToHtml(...)` wrapped in `MarkupString`) in `Docs.razor`'s Preview mode — pure C#, no JS, consistent with the project's no-JS-frameworks rule.

## Work hierarchy, roll-up and boards
- Every `KanbanTask` has a `Type` and an optional `ParentId`; the parent must be one level up (`StatusRollup.ParentTypesFor`): Product under Business or Support, Technical under Product. Business and Support items never have a parent. A type can't change while the item has children.
- Status roll-up is upward only: after any status, parent or delete change, `KanbanService.RollUpAsync` recalculates the parent with `StatusRollup.Compute` and walks up. It runs as the system (logged with a null user, `StatusSetByRollup = true`) and may update parents the actor can't edit. Moving a parent never moves its children.
- Support reports are top-level like Business, with Product items as children; they appear as roots on the Requirements page.
- Finished Business/Support/Product parents go to Review, not Done: a person confirms. A manual status change clears `StatusSetByRollup`.
- An item and everything under it live on one board: a parent and its children share a board, and a blocker shares the board of the item it blocks (`HierarchyRules`, checked in `ValidateParentAsync` and `ViewableBlockersAsync`). `GetTasksAsync(viewerId)` returns all boards; `Home.razor` filters by the `?board=` query. Private children are counted in progress but their titles stay hidden.
- Mutating task methods return `TaskSaveResult` (error text is an English translation key) and write `TaskActivity` rows via `Log`.
- New board numbers come from `Board.NextNumber`. Changing the board of a top item moves its whole tree (`MoveTreeAsync`): every moved item gets a new key, leaves its sprint, and blocking links that would cross boards are removed, all logged. A child cannot change board on its own; detach it first.


## Roles and permissions
- One role per user (`User.Role`, stored as a number; new roles are appended): Admin, Member, ProductManager, Developer, SupportAgent. The table lives in `RoleAccess` and is fixed in code. Roles are derived from one another with inclusions and exclusions, so a change is one line there plus a test in `RoleAccessTests`.
- Member keeps what everyone could do before roles existed. Developer sees every type, builds technical tasks and works on product items, but doesn't plan sprints or touch business/support items. Support agent sees, files and edits support reports only (no requirements, sprints, or children of a report). Product manager is a member plus Docs and `CreateBoards` (creates boards and manages the ones where they are Manager; `ManageBoards`, i.e. labels, stays admin).
- Three layers must all allow an action on an item: the private-task sharing rules (`CanView/CanEdit/CanManage(userId)`), the role, and the actor's level on the item's board. Always use the `AccessContext` overloads `CanView/CanEdit/CanDelete(access)` on `KanbanTask`, which check all three. Viewers read and comment; Contributors create, edit, move, delete, plan sprints and log time; Managers also manage the board. Moving an item to another board needs Contributor there, and everyone on the moved items (assignee, associates, sharees) needs access to it; assignees, associates and sharees added to an item must be able to open its board (`ValidatePeopleAsync`, admins always can).
- The service never trusts the UI: every `KanbanService` method loads an `AccessContext` from the database (`AccessLoader.LoadAsync`), filters `GetTasksAsync`, My work, triage, the support dashboard, release notes, comments, activity, sprints, boards and the sprint report by viewable types and boards, and refuses create/edit/delete/move and sprint management the role or level lacks. Sprint-management methods take `actorId` and need `ManageSprints` plus Contributor on the sprint's board. `GetBoardsAsync`, `GetSprintsAsync`, `GetOpenSprintsAsync`, `GetActiveSprintAsync` and `FindByKeyAsync` take the viewer. Notifications and due reminders skip people who can't open the item's board (`INotifierStrategy` gets the allowed recipient ids). The page pickers (`GetBoardPeopleAsync`) only offer people who can open the chosen board.
- Pages are gated with `[Authorize(Policy = nameof(Permission.X))]` (one policy is registered per `Permission`); nav links use `<AuthorizeView Policy="@nameof(Permission.X)">`. Don't use `Roles="Admin"`. A signed-in user without access is sent to `/` by `RedirectToLogin`.
- `LogTime` (everyone except support agents) and `ViewTimeReport` (admins only) cover the work log; see `WorkLogService`.
- The cookie's role claim is refreshed from the database on every request (`OnValidatePrincipal`), so a role change applies at once and a deleted user's session ends.

## Board lists per type
- The lists are fixed in code (`BoardLists`), not configurable — configurable workflows stay out of scope. Discovery is used by Business, Support and Product items; Testing by Product and Technical; To Do, In Progress, Review and Done by all.
- A type filter on the board hides the lists none of the chosen types use. With no filter all six show; while dragging, lists the card's type doesn't use are dimmed and refuse the drop. The service re-checks (`UpdateTaskOrdersAsync` skips such items, create/update map to `BoardLists.Nearest`).
- New Business, Support and Product items start in Discovery, Technical tasks in To Do. Each list has a stage (not started, active, review, done) and roll-up works on stages, so Discovery counts like To Do and Testing like In Progress.
- GitLab webhook moves still go to Review/Done by board order; Testing is not part of that flow yet.
## Sprints
- Optional per board: a sprint has dates (default 14 days), a goal and a state; at most one Active per board. `SprintId` null = backlog.
- Only Technical items, and Product items without children, go into a sprint (`SprintRules.CanBeInSprint`). Estimates are optional story points 1, 2, 3, 5, 8.
- Closing records committed/finished points, then moves unfinished items to a planned sprint or the backlog. Moving an item to another board clears its sprint.
- The board's switcher (Active sprint / Backlog / All work, `?sprint=`) only appears while the board has an open sprint; it defaults to the active sprint. WIP limits are soft (amber header); grouping by assignee/parent/priority is a view setting only.

## Labels, blockers and GitLab
- `KanbanTask.BlockedBy`/`Blocking` is a self many-to-many (`TaskBlocks`); an item is blocked while any blocker isn't Done. `UpdateTaskAsync` refuses self-blocks and cycles.
- The panel sends labels and blockers as id-only stubs on the task; the service swaps in tracked rows before saving.
- Webhook: `POST /integrations/gitlab/{boardId}`, secret in `X-Gitlab-Token` compared in constant time against `Board.GitLabSecret` (encrypted). Handling must stay idempotent: links upsert by URL, statuses only move forward (open → Review, draft → In Progress, merged → Done), only childless items move and parents follow via roll-up. Changes are logged with a null user.
- `GET /i/{key}` redirects a key such as `BX-42` to the item (used by GitLab's custom issue tracker setting).

## Drag-and-drop pattern (Home.razor)
Three state fields drive the board:
- `_draggingTaskId` (int?) — set by `@ondragstart` on a card, cleared by `@ondragend` / after drop.
- `_dragOverStatus` (KanbanTaskStatus?) — set by `@ondragenter` on a column, cleared after drop.
- Column divs need `@ondragover:preventDefault` to enable the drop event (browser default blocks it).
- `OnDropAsync` performs an **optimistic update**: mutates `task.Status` in the local list before awaiting the service call, so the UI re-renders immediately.

Do NOT introduce JSInterop or external libraries for drag-and-drop — native Blazor events are sufficient.

## Themes
- Dark (default) and light, stored on `User.Theme` and carried as the `Theme` claim; `App.razor` puts `class="light"` on `<html>`.
- Tailwind's `slate-*` and `white` colours read CSS variables (`--s50`…`--s950`, `--c-white` in `wwwroot/app.css`), which the light theme swaps. Keep using the existing slate classes; don't add `dark:` variants.
- Text that sits on a coloured button or badge must stay white in both themes: use `text-onaccent`, not `text-white`.
- Accent text (`text-indigo-300/400`, `text-amber-400`, `text-red-400` and the other coloured shades) is written for dark surfaces; `html.light` overrides them to the -700 shades in `app.css`. Keep using the -300/-400 classes and add a new colour family to that block if you introduce one.

## Tailwind usage
- CDN is in `App.razor` (`<script src="https://cdn.tailwindcss.com">`). No build step needed.
- Do not mix Bootstrap classes — Bootstrap CSS has been removed entirely.
- Colour scheme: `slate-950` page background, `slate-900` column background, `slate-800` card background.
- Status accent colours: blue = ToDo, amber = InProgress, purple = Review, emerald = Done.
- Styling helpers are `private static string` methods at the bottom of the `@code` block in `Home.razor`.

## Global namespace imports
`Components/_Imports.razor` includes `@using BoardX.Models`, `@using BoardX.Services`, `@using BoardX.Components.Shared`, `@using Microsoft.AspNetCore.Authorization` and `@using Microsoft.AspNetCore.Components.Authorization` — do not repeat them in individual components.

## Coding conventions
- Primary constructors (`public class Foo(IBar bar)`) — do not revert to field injection.
- Collection initialisers use `[]` not `new List<>()`.
- All DB calls are `async`; suffix method names with `Async`.
- No comments unless the WHY is non-obvious.
- No summary XML docs on internal types.

## Adding new features
1. Add/modify entity in `Models/`.
2. Update `AppDbContext` (add `DbSet`, update seed if needed).
3. Add method to `KanbanService` (or a new service for a distinct domain).
4. Register new services in `Program.cs`.
5. Build Razor components under `Components/Pages/` or `Components/Shared/`.

## Running the project
```
dotnet restore
dotnet run --project BoardX
```
Dev env vars (admin `admin` / `admin12345`) come from `Properties/launchSettings.json`. Data (SQLite `boardx.db`, Data Protection keys) goes to `BOARDX_DATA_PATH`, default `BoardX/App_Data/`. See `.env.example` for all variables.

## Out of scope (do not add without discussion)
- Full ASP.NET Core Identity (registration, roles, password reset) — the simple cookie-auth pattern above covers current needs
- JS-based drag-and-drop libraries
- Admin-editable roles and permission matrices, several roles per user, custom fields and configurable workflows (access per board is by membership level, see Roles and permissions)
