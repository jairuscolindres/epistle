# Epistle progress

Ticket order is defined in `AGENT.md`; full ticket descriptions are in `tickets/`.

- [~] TICKET-01 — .NET/Blazor WebAssembly scaffold, Npgsql connection from `.env`, Supabase JWT validation, repeatable schema, RLS, Storage policies, and auth UI. Schema is applied and the configured anon key is accepted by Supabase Auth; an account-level sign-in remains to be exercised.
- [~] TICKET-02 — Authenticated, owner-scoped letter create/read/update/delete API and saved letter library. Build passes; account-level API workflow remains to be exercised.
- [~] TICKET-03 — Categorized bouquet builder, ready-made bouquets, high-resolution PNG export, Supabase Storage upload, and attachment. Build passes; account-level Storage upload remains to be exercised.
- [x] TICKET-04 — Vintage letter canvas, stickers, bouquet attachment, PNG export, and save flow.
- [x] TICKET-05 — Private design shelf with reopen, duplicate, and delete actions.
- [x] TICKET-06 — Public bouquet gallery with copy-to-library action.
- [~] TICKET-07 — Documentation, successful build, hosted-page check, live database health check, schema application, and Supabase Auth settings check are complete. The WebAssembly loader and favicon now return 200, while an anonymous private-API request returns 401. Account-level workflow verification remains.

## Architecture and setup

- ASP.NET Core .NET 10 hosts a Blazor WebAssembly client and authenticated minimal API.
- Npgsql connects to Supabase PostgreSQL using server-only `DB_*` values loaded from `.env`.
- Supabase Auth signs in users in the client; server endpoints validate JWTs and derive the record owner from the token subject.
- Private PNGs are stored in the private Supabase bucket. Community PNGs use the public community bucket. Bucket RLS restricts uploads to a user's own folder.
- `database/schema.sql` is idempotent and must be run in the Supabase SQL editor once.
- `.env` contains the database credentials and Supabase public anon key. The project URL is derived from `DB_HOST`.
- Use `cmd /c scripts\dotnet.cmd ...` if this terminal does not recognize `dotnet` through PATH.
- This app intentionally has no message delivery, scheduling, recipient, SMTP, or mail-worker feature.

## Remaining live setup

1. Sign in with a Supabase account and verify owner isolation, artwork upload, and community visibility against the live project.
