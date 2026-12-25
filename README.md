# Teacups

Reusable .NET libraries and project templates. For UI controls and helpers, see [Teacups UI](https://github.com/okisioli/teacups-ui).

## Packages

### General functionality

| Package | Purpose |
| --- | --- |
| [Okisioli.Teacups.Core](src/Okisioli.Teacups.Core) | Platform-neutral helpers for .NET applications. |
| [Okisioli.Teacups.Prompts](src/Okisioli.Teacups.Prompts) | Startup loading and keyed lookup for Markdown prompts. |
| [Okisioli.Teacups.Sharing](src/Okisioli.Teacups.Sharing) | Generation of short public IDs and readable random codes. |
| [Okisioli.Teacups.System](src/Okisioli.Teacups.System) | System and process utilities. |
| [Okisioli.Teacups.System.Windows](src/Okisioli.Teacups.System.Windows) | Native Windows window utilities for `net10.0-windows`. |
| [Okisioli.Teacups.Templates](templates) | .NET project templates, including Basic Library. |

### Accounts and auth

| Package | Purpose |
| --- | --- |
| [Okisioli.Teacups.Auth](src/Okisioli.Teacups.Auth) | Provider-neutral authentication contracts. |
| [Okisioli.Teacups.Auth.Cookies](src/Okisioli.Teacups.Auth.Cookies) | Cookie-based authentication for ASP.NET Core. |
| [Okisioli.Teacups.Auth.Supabase](src/Okisioli.Teacups.Auth.Supabase) | Supabase authentication for .NET applications. |
| [Okisioli.Teacups.Connect.GitHub](src/Okisioli.Teacups.Connect.GitHub) | GitHub account connections via OAuth and the GitHub CLI. |
| [Okisioli.Teacups.Connect.Spotify](src/Okisioli.Teacups.Connect.Spotify) | Spotify account connections via OAuth for desktop, mobile, and server apps. |
| [Okisioli.Teacups.Store](src/Okisioli.Teacups.Store) | Provider-neutral contracts for secure key-value storage. |
| [Okisioli.Teacups.Store.Maui](src/Okisioli.Teacups.Store.Maui) | Secure key-value storage backed by .NET MAUI. |

### Media

| Package | Purpose |
| --- | --- |
| [Okisioli.Teacups.Media](src/Okisioli.Teacups.Media) | FFmpeg audio extraction and subtitle conversion, plus yt-dlp video downloads. |
| [Okisioli.Teacups.Media.Abstractions](src/Okisioli.Teacups.Media.Abstractions) | Contracts for audio extraction, subtitle conversion, and video downloads. |
| [Okisioli.Teacups.Media.Subs](src/Okisioli.Teacups.Media.Subs) | Framework-independent subtitle loading and playback. |

## Templates

Install the template package and create a .NET library project.

```sh
dotnet new install Okisioli.Teacups.Templates
dotnet new teacups-lib -n MyLibrary
```
