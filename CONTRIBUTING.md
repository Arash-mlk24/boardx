# Contributing to BoardX

Thanks for helping! Bug reports, fixes, features and translations are all welcome.

## Before you start

- **Bugs:** open an issue with steps to reproduce, what you expected and what happened.
- **Features:** open an issue first to discuss the idea, so your work isn't wasted if it doesn't fit.
- **Security problems:** don't open a public issue; see [SECURITY.md](SECURITY.md).

## Development setup

1. Install the [.NET 10 SDK](https://dotnet.microsoft.com/download).
2. Run `dotnet run --project BoardX`.
3. Sign in with `admin` / `admin12345`. These values are for development only and come from `BoardX/Properties/launchSettings.json`.

Local data is stored in `BoardX/App_Data/`. Delete that folder to start fresh.

## Making changes

- Keep each pull request focused on one thing.
- Follow the existing style. `.editorconfig` covers most of it, and [CLAUDE.md](CLAUDE.md) describes the architecture and conventions in detail. The key rules:
  - Use primary constructors, `[]` collection expressions, and an `Async` suffix on async methods.
  - Inject `IDbContextFactory<AppDbContext>`, never `AppDbContext` directly.
  - Add an EF Core migration for every model change: `dotnet ef migrations add <Name> --project BoardX`.
- **User-visible text** must go through the localizer: `@L["Your English text"]`. Add the Persian translation to `BoardX/Resources/SharedResource.fa.resx`. If you don't speak Persian, say so in the PR and a maintainer will add it.
- **Layout** must work left-to-right and right-to-left. Use logical Tailwind classes (`ms-`, `me-`, `ps-`, `pe-`, `start-`, `end-`, `text-start`) instead of `ml-`, `mr-`, `pl-`, `pr-`, `left-`, `right-`.
- **Dates** must be shown with `DateHelper.Format(date, Calendar)` and picked with `<DatePicker>`, so both the Gregorian and Jalali calendars work.
- Make sure `dotnet build` passes with no new warnings.

## Adding a new language

1. Copy `BoardX/Resources/SharedResource.fa.resx` to `SharedResource.<code>.resx` (for example `de`) and translate the `<value>` entries. Keep the `name` keys unchanged.
2. Add the code to `AppCultures.Supported` in `BoardX/Localization/AppCultures.cs`, and add it to the language lists on the login and Preferences pages.
3. Check the app with the new language.

## Commit messages

Write a short summary line in the imperative mood ("Add due-date filter", not "Added…"). If it helps, follow it with a blank line and an explanation of *why*.

## Code of conduct

By taking part you agree to follow our [Code of Conduct](CODE_OF_CONDUCT.md).
