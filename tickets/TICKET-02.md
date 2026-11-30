# TICKET-02 — Saved letter library

## Goal
Let authenticated users save, edit, reopen, and delete their own letter designs.

## Tasks
- Implement owner-scoped letter CRUD APIs and storage of structured editor configuration.
- Add title, saved timestamp, optional bouquet reference, and artwork URL.
- Validate ownership from the verified Supabase token, not a client-supplied owner ID.

## Acceptance
- Users can create, update, reopen, and delete their own designs.
- A user cannot access or change another user's designs.
- Saved designs reopen with their text and decorative elements intact.
