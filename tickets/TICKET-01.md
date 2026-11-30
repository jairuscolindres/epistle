# TICKET-01 — Solution, database, and authentication

## Goal
Create the .NET/Blazor WebAssembly app, configure Tailwind, Supabase PostgreSQL, RLS, Storage, and Supabase Auth.

## Tasks
- Create a .NET solution with a Blazor WebAssembly client and ASP.NET Core API.
- Load database settings from `.env` on the server only.
- Create profile, bouquet, and letter tables; enable RLS and owner policies.
- Configure JWT validation and authenticated API access.
- Add an owner-scoped Supabase Storage bucket for PNG artwork.

## Acceptance
- Client and server build successfully.
- Sign-up/sign-in and sign-out work against the configured Supabase project.
- Schema is repeatable and RLS restricts private records and artwork to their owner.
- No database credentials are shipped to the browser.
