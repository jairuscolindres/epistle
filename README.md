# Epistle

Epistle is a Blazor WebAssembly design studio for vintage letters and virtual bouquets. Save designs to a private library, export them as high-resolution PNGs, and optionally share bouquets with the community. The product does not send or deliver messages.

## Requirements

- .NET 10 SDK
- A Supabase project with PostgreSQL, Auth, and Storage enabled
- The existing server-side database values in `.env`: `DB_HOST`, `DB_PORT`, `DB_NAME`, `DB_USER`, and `DB_PASSWORD`
- `SUPABASE_URL` and `SUPABASE_ANON_KEY` from Supabase Project Settings → API

The project-local wrapper uses the installed SDK even when Codex's terminal PATH is stale. In PowerShell, run `cmd /c scripts\dotnet.cmd --version` or `cmd /c scripts\dotnet.cmd run` from the project root.

## First-time setup

1. Copy `.env.example` to `.env` if those Supabase settings are not already in `.env`. Keep the `DB_*` values already supplied; add `SUPABASE_URL` and the public anon key. The anon key is intended for browser clients; never place the database password in client configuration.
2. Apply [`database/schema.sql`](database/schema.sql) in the Supabase SQL editor, or run `cmd /c scripts\dotnet.cmd run --no-build -- --apply-schema`. The script creates/upgrades the profiles, letters, and bouquets tables, owner policies, two artwork buckets, and example bouquets while retaining earlier letter data.
3. Restore packages with `cmd /c scripts\dotnet.cmd restore`.
4. Start the hosted Blazor app with `cmd /c scripts\dotnet.cmd run`.
5. Open the local URL printed in the terminal and create an account.

The server uses Npgsql and reads `.env` directly. Supabase Auth tokens are validated by the .NET API. Artwork uploads use the signed-in user's token and Storage policies; private artwork stays in a private bucket, while artwork for public community bouquets uses the public community bucket.

## Workflows

- Compose and save vintage letter designs; reopen, duplicate, update, or delete them from the private shelf.
- Choose main flowers, secondary flowers, fillers, and custom wrap to make a bouquet.
- Start from a ready-made bouquet, attach a bouquet to a letter, and export either design as a PNG.
- Save bouquets privately or share them in the public gallery; copy community designs into your own shelf.

## Development notes

- `AGENT.md` defines the project boundaries. Ticket files live in `tickets/` and are ordered by number.
- `PROGRESS.md` tracks the implementation and any remaining Supabase setup.
- `.env` is ignored by Git. Do not commit database credentials.
