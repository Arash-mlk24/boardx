# Changelog

All notable changes to BoardX are listed here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Added
- Multiple boards, each with its own key prefix; admins manage them on the new Boards page.
- Item types: Business requirement, Product item and Technical task, linked parent to child, with a template per type.
- Automatic status roll-up: a parent follows its children (In Progress once any starts, Review when all reach Review or Done; Business and Product items stop at Review for a person to confirm).
- Short item keys such as `BX-42`, shown on cards and searchable.
- Activity log on each item, including automatic status changes.
- Discipline and bug flag on technical tasks; a warning before marking a product item Done with unchecked acceptance criteria.

## [0.1.0] - 2026-12-13

### Added
- First open-source version of BoardX: Kanban board, private tasks, Docs (Markdown/PDF), Telegram/email notifications and backups.
- Docker image configured through `BOARDX_*` environment variables, with the admin account created on first start.
- English and Persian languages, with right-to-left layout.
- Gregorian and Jalali calendars, chosen separately from the language, set per user on the Preferences page.

### Fixed
- Daily backup failing on Windows because the temporary backup file stayed locked.
