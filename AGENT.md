# Epistle project brief

Build Epistle, a Blazor WebAssembly application for creating vintage-style digital letters and virtual bouquets. Users can save designs privately, export them as PNG files, attach bouquets to letters, and optionally share bouquets with the community.

## Scope rules

- This product is a design studio and personal library. It does not send, schedule, or deliver letters or messages. Do not add email delivery, SMTP, recipient addresses, send workflows, reminders, or delivery workers.
- Use C# Blazor WebAssembly for the frontend, Tailwind CSS for styling, and JavaScript interop for high-resolution PNG export and interactive placement.
- Use Supabase for PostgreSQL, authentication, and Storage. Use the .NET backend for secure database operations and verify Supabase access tokens.
- Work through the implementation tickets in `tickets/` in numeric order. Complete and verify each ticket before beginning the next.
- Keep `PROGRESS.md` current with ticket status, decisions, and required setup. Never include credentials in source files.
- Preserve the user's design when saving or exporting. Store reusable design configuration and generated artwork.

## Tickets

1. [TICKET-01 — Solution, database, and authentication](tickets/TICKET-01.md)
2. [TICKET-02 — Saved letter library](tickets/TICKET-02.md)
3. [TICKET-03 — Bouquet builder and PNG export](tickets/TICKET-03.md)
4. [TICKET-04 — Vintage letter editor and export](tickets/TICKET-04.md)
5. [TICKET-05 — Design library and editing flows](tickets/TICKET-05.md)
6. [TICKET-06 — Community bouquet gallery](tickets/TICKET-06.md)
7. [TICKET-07 — Verification and documentation](tickets/TICKET-07.md)
