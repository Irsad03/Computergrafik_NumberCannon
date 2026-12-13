-- =====================================================================
--  Number Cannon – Supabase setup
--
--  Run this once: Supabase → SQL Editor → New query → paste → Run.
--  Running it again is safe (it only creates what is missing and
--  replaces the functions and policies).
--
--  What it builds:
--    classes ....... one row per class, owned by a teacher (Supabase Auth user),
--                    with the walls the teacher opened (open_walls)
--    player_logs ... one row per child, class AND computer: the child's
--                    teacher_log.json from that computer. A child who plays on
--                    two computers has two rows; the dashboard adds them up.
--                    Names are compared without upper/lower case ("Ali" = "ali").
--
--  Who may do what:
--    the game (publishable key, no login) ... ONLY the functions below:
--        class_info(code)                 -> class name + open walls (or null)
--        class_name(code)                 -> is this class code valid?
--        submit_log(code, student, data, device) -> save the child's data
--      It can never read other children's data.
--    a teacher (logged in) .................. creates classes and reads /
--      deletes only the data of HER OR HIS OWN classes.
-- =====================================================================


-- ---------------------------------------------------------------------
--  Class codes: 6 characters without 0/O and 1/I/L, e.g. "7K2QXP"
-- ---------------------------------------------------------------------
create or replace function public.new_join_code()
returns text
language sql
volatile
set search_path = ''
as $$
  select string_agg(substr('ABCDEFGHJKMNPQRSTUVWXYZ23456789', 1 + floor(random() * 31)::int, 1), '')
  from generate_series(1, 6);
$$;


-- ---------------------------------------------------------------------
--  Tables
-- ---------------------------------------------------------------------
create table if not exists public.classes (
  id          uuid primary key default gen_random_uuid(),
  teacher_id  uuid not null default auth.uid() references auth.users (id) on delete cascade,
  name        text not null check (char_length(name) between 1 and 60),
  join_code   text not null unique default public.new_join_code(),
  created_at  timestamptz not null default now()
);

create table if not exists public.player_logs (
  class_id    uuid not null references public.classes (id) on delete cascade,
  student     text not null check (char_length(student) between 1 and 40),
  data        jsonb not null,
  updated_at  timestamptz not null default now(),
  primary key (class_id, student)
);

create index if not exists classes_teacher_idx on public.classes (teacher_id);

-- One row per child AND computer (added in December 2026):
--   device ....... a random id of the computer, sent by the game
--   student_key .. the name in lower case, so "Ali" and "ali" are one child
alter table public.player_logs add column if not exists device text not null default '';
alter table public.player_logs add column if not exists student_key text
  generated always as (lower(trim(student))) stored;

-- Rows from before that differ only in upper/lower case ("Ali" and "ali") get
-- an own device tag, so nothing is lost; the dashboard adds them up.
update public.player_logs a
   set device = 'old-' || md5(a.student)
  from public.player_logs b
 where a.device = '' and b.device = ''
   and a.class_id = b.class_id and a.student_key = b.student_key and a.student <> b.student;

alter table public.player_logs drop constraint if exists player_logs_pkey;
alter table public.player_logs add constraint player_logs_pkey primary key (class_id, student_key, device);

-- Which walls the children may play. A wall is a number 0..39:
--   world * 5 + wall   (world 1 wall 1 = 0, world 1 wall 5 = 4, world 2 wall 1 = 5, ...)
-- Worlds 1-5: times tables, division, terms (walls 0..24).
-- Worlds 6-8: plus, minus, mixed up to 100 (walls 25..39, added December 2026).
-- A new class starts with world 1 open.
alter table public.classes
  add column if not exists open_walls smallint[] not null default '{0,1,2,3,4}';

-- The allowed walls (replaced, so a database from before also accepts 25..39).
alter table public.classes drop constraint if exists classes_open_walls_check;
alter table public.classes add constraint classes_open_walls_check
  check (open_walls <@ '{0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39}'::smallint[]);


-- ---------------------------------------------------------------------
--  Row Level Security: without a policy nobody gets anything
-- ---------------------------------------------------------------------
alter table public.classes     enable row level security;
alter table public.player_logs enable row level security;

drop policy if exists "teacher reads own classes"   on public.classes;
drop policy if exists "teacher creates classes"     on public.classes;
drop policy if exists "teacher renames own classes" on public.classes;
drop policy if exists "teacher deletes own classes" on public.classes;
drop policy if exists "teacher reads own students"   on public.player_logs;
drop policy if exists "teacher deletes own students" on public.player_logs;

create policy "teacher reads own classes" on public.classes
  for select to authenticated
  using (teacher_id = (select auth.uid()));

create policy "teacher creates classes" on public.classes
  for insert to authenticated
  with check (teacher_id = (select auth.uid()));

create policy "teacher renames own classes" on public.classes
  for update to authenticated
  using (teacher_id = (select auth.uid()))
  with check (teacher_id = (select auth.uid()));

create policy "teacher deletes own classes" on public.classes
  for delete to authenticated
  using (teacher_id = (select auth.uid()));

create policy "teacher reads own students" on public.player_logs
  for select to authenticated
  using (exists (select 1 from public.classes c
                 where c.id = player_logs.class_id and c.teacher_id = (select auth.uid())));

create policy "teacher deletes own students" on public.player_logs
  for delete to authenticated
  using (exists (select 1 from public.classes c
                 where c.id = player_logs.class_id and c.teacher_id = (select auth.uid())));

-- Table rights: the game (anon) gets none, teachers only what the policies allow.
-- A teacher may change only the name and the open walls of a class (not the code or the owner).
revoke all on public.classes, public.player_logs from anon, authenticated;
grant select, insert, delete on public.classes to authenticated;
grant update (name, open_walls) on public.classes to authenticated;
grant select, delete on public.player_logs to authenticated;


-- ---------------------------------------------------------------------
--  Functions for the game
-- ---------------------------------------------------------------------

-- Name and open walls of a class, or null if the code does not exist:
--   {"name": "4B", "open_walls": [0,1,2,3,4]}
create or replace function public.class_info(p_code text)
returns json
language sql
stable
security definer
set search_path = ''
as $$
  select json_build_object('name', c.name, 'open_walls', c.open_walls)
  from public.classes c where c.join_code = upper(trim(p_code));
$$;

-- Returns the name of the class, or null if the code does not exist.
create or replace function public.class_name(p_code text)
returns text
language sql
stable
security definer
set search_path = ''
as $$
  select c.name from public.classes c where c.join_code = upper(trim(p_code));
$$;

-- Saves (or replaces) the data of one child in one class, from one computer.
-- The old version without p_device is removed; games that do not send a
-- device yet still work (p_device is then '').
drop function if exists public.submit_log(text, text, jsonb);

create or replace function public.submit_log(p_code text, p_student text, p_data jsonb, p_device text default '')
returns void
language plpgsql
security definer
set search_path = ''
as $$
declare
  v_class  uuid;
  v_name   text := trim(p_student);
  v_device text := coalesce(trim(p_device), '');
begin
  select c.id into v_class from public.classes c where c.join_code = upper(trim(p_code));
  if v_class is null then
    raise exception 'unknown class code' using errcode = 'P0001';
  end if;

  if v_name is null or char_length(v_name) = 0 or char_length(v_name) > 40 then
    raise exception 'invalid name' using errcode = 'P0001';
  end if;

  if char_length(v_device) > 64 then
    raise exception 'invalid device' using errcode = 'P0001';
  end if;

  -- 1 MB: a child who plays every wall of world 5 many times stays below it
  if p_data is null or jsonb_typeof(p_data) <> 'object' or octet_length(p_data::text) > 1000000 then
    raise exception 'invalid data' using errcode = 'P0001';
  end if;

  insert into public.player_logs (class_id, student, device, data, updated_at)
  values (v_class, v_name, v_device, p_data, now())
  on conflict (class_id, student_key, device)
  do update set student = excluded.student, data = excluded.data, updated_at = now();
end;
$$;

revoke all on function public.class_info(text)               from public;
revoke all on function public.class_name(text)               from public;
revoke all on function public.submit_log(text, text, jsonb, text) from public;
revoke all on function public.new_join_code()                 from public, anon;
grant execute on function public.class_info(text)             to anon, authenticated;
grant execute on function public.class_name(text)             to anon, authenticated;
grant execute on function public.submit_log(text, text, jsonb, text) to anon, authenticated;
grant execute on function public.new_join_code()               to authenticated;

-- Tell the API about the new columns and functions right away.
notify pgrst, 'reload schema';
