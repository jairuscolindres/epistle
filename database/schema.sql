-- Epistle schema for Supabase PostgreSQL. Safe to apply repeatedly.
create extension if not exists pgcrypto;

create table if not exists public.profiles (
  id uuid primary key references auth.users(id) on delete cascade,
  email text not null unique,
  display_name text,
  created_at timestamptz not null default now()
);

create table if not exists public.bouquets (
  id uuid primary key default gen_random_uuid(),
  user_id uuid references auth.users(id) on delete cascade,
  title text not null,
  config_json jsonb not null default '{}'::jsonb,
  image_path text,
  is_public boolean not null default false,
  is_premade boolean not null default false,
  created_at timestamptz not null default now(),
  updated_at timestamptz not null default now()
);

create table if not exists public.letters (
  id uuid primary key default gen_random_uuid(),
  user_id uuid not null references auth.users(id) on delete cascade,
  title text not null default 'Untitled letter',
  config_json jsonb not null default '{}'::jsonb,
  image_path text,
  bouquet_id uuid references public.bouquets(id) on delete set null,
  created_at timestamptz not null default now(),
  updated_at timestamptz not null default now()
);

-- Additive upgrade path from the first draft schema; retains its original columns and rows.
alter table public.bouquets add column if not exists image_path text;
alter table public.bouquets add column if not exists updated_at timestamptz not null default now();
alter table public.letters add column if not exists user_id uuid references auth.users(id) on delete cascade;
alter table public.letters add column if not exists title text not null default 'Untitled letter';
alter table public.letters add column if not exists config_json jsonb not null default '{}'::jsonb;
alter table public.letters add column if not exists image_path text;
alter table public.letters add column if not exists bouquet_id uuid references public.bouquets(id) on delete set null;
alter table public.letters add column if not exists updated_at timestamptz not null default now();
do $upgrade$
begin
  if exists(select 1 from information_schema.columns where table_schema='public' and table_name='letters' and column_name='sender_id') then
    execute 'update public.letters set user_id=sender_id where user_id is null';
  end if;
  if exists(select 1 from information_schema.columns where table_schema='public' and table_name='letters' and column_name='subject') then
    execute 'update public.letters set title=subject where title=''Untitled letter'' and subject is not null';
  end if;
  if exists(select 1 from information_schema.columns where table_schema='public' and table_name='letters' and column_name='letter_config_json') then
    execute 'update public.letters set config_json=letter_config_json where config_json=''{}''::jsonb and letter_config_json is not null';
  end if;
  if exists(select 1 from information_schema.columns where table_schema='public' and table_name='letters' and column_name='created_at') then
    execute 'update public.letters set updated_at=created_at where updated_at is null';
  end if;
end
$upgrade$;
alter table public.letters alter column user_id set not null;

create index if not exists bouquets_public_idx on public.bouquets(created_at desc) where is_public=true;
create index if not exists bouquets_owner_idx on public.bouquets(user_id,updated_at desc);
create index if not exists letters_owner_idx on public.letters(user_id,updated_at desc);

alter table public.profiles enable row level security;
alter table public.bouquets enable row level security;
alter table public.letters enable row level security;

drop policy if exists "profiles select own" on public.profiles;
create policy "profiles select own" on public.profiles for select using(auth.uid()=id);
drop policy if exists "profiles insert own" on public.profiles;
create policy "profiles insert own" on public.profiles for insert with check(auth.uid()=id);
drop policy if exists "profiles update own" on public.profiles;
create policy "profiles update own" on public.profiles for update using(auth.uid()=id) with check(auth.uid()=id);

drop policy if exists "bouquets public and owner read" on public.bouquets;
create policy "bouquets public and owner read" on public.bouquets for select using(is_public or is_premade or auth.uid()=user_id);
drop policy if exists "bouquets owner create" on public.bouquets;
create policy "bouquets owner create" on public.bouquets for insert with check(auth.uid()=user_id);
drop policy if exists "bouquets owner update" on public.bouquets;
create policy "bouquets owner update" on public.bouquets for update using(auth.uid()=user_id) with check(auth.uid()=user_id);
drop policy if exists "bouquets owner delete" on public.bouquets;
create policy "bouquets owner delete" on public.bouquets for delete using(auth.uid()=user_id);

drop policy if exists "letters owner read" on public.letters;
create policy "letters owner read" on public.letters for select using(auth.uid()=user_id);
drop policy if exists "letters owner create" on public.letters;
create policy "letters owner create" on public.letters for insert with check(auth.uid()=user_id);
drop policy if exists "letters owner update" on public.letters;
create policy "letters owner update" on public.letters for update using(auth.uid()=user_id) with check(auth.uid()=user_id);
drop policy if exists "letters owner delete" on public.letters;
create policy "letters owner delete" on public.letters for delete using(auth.uid()=user_id);
drop policy if exists "letters owner select drafts and sent only" on public.letters;
drop policy if exists "letters owner create drafts" on public.letters;
drop policy if exists "letters owner update drafts" on public.letters;
drop policy if exists "letters owner delete drafts" on public.letters;

-- Private artwork is owner-only. Public gallery artwork has its own public bucket.
insert into storage.buckets(id,name,public) values('epistle-private','epistle-private',false),('epistle-community','epistle-community',true) on conflict(id) do nothing;
drop policy if exists "private artwork owner access" on storage.objects;
create policy "private artwork owner access" on storage.objects for all to authenticated using(bucket_id='epistle-private' and (storage.foldername(name))[1]=auth.uid()::text) with check(bucket_id='epistle-private' and (storage.foldername(name))[1]=auth.uid()::text);
drop policy if exists "community artwork owner upload" on storage.objects;
create policy "community artwork owner upload" on storage.objects for insert to authenticated with check(bucket_id='epistle-community' and (storage.foldername(name))[1]=auth.uid()::text);
drop policy if exists "community artwork owner update" on storage.objects;
create policy "community artwork owner update" on storage.objects for update to authenticated using(bucket_id='epistle-community' and (storage.foldername(name))[1]=auth.uid()::text) with check(bucket_id='epistle-community' and (storage.foldername(name))[1]=auth.uid()::text);
drop policy if exists "community artwork owner delete" on storage.objects;
create policy "community artwork owner delete" on storage.objects for delete to authenticated using(bucket_id='epistle-community' and (storage.foldername(name))[1]=auth.uid()::text);

insert into public.bouquets(title,config_json,is_public,is_premade) select s.title,s.config,true,true from (values
 ('Sunday Market','{"main":["🌷","🌹"],"secondary":["🌼"],"fillers":["🌿"],"wrap":"kraft"}'::jsonb),
 ('A Little Sunshine','{"main":["🌻"],"secondary":["🌸","🌼"],"fillers":["🍃"],"wrap":"linen"}'::jsonb),
 ('Soft Morning','{"main":["🌸"],"secondary":["💐"],"fillers":["✨","🌿"],"wrap":"blush"}'::jsonb)
) as s(title,config) where not exists(select 1 from public.bouquets b where b.title=s.title and b.is_premade);
