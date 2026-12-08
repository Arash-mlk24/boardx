# Changelog

All notable changes to BoardX are listed here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Added
- First open-source version of BoardX: Kanban board, private tasks, Docs (Markdown/PDF), Telegram/email notifications and backups.
- Docker image configured through `BOARDX_*` environment variables, with the admin account created on first start.
- English and Persian languages, with right-to-left layout.
- Gregorian and Jalali calendars, chosen separately from the language, set per user on the Preferences page.

### Fixed
- Daily backup failing on Windows because the temporary backup file stayed locked.
