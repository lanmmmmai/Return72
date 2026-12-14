-- "Hỏi Saly": bộ tư liệu + đếm lượt hỏi mỗi ngày. Chỉ hàm saly-ask (service role) đọc/ghi; game không truy cập trực tiếp.
create table if not exists public.saly_knowledge (
  id         text primary key,
  kind       text not null default 'lich_su',
  title      text not null,
  keywords   text not null default '',
  body       text not null,
  source     text not null default '',
  check_note text not null default '',
  approved   boolean not null default false,
  updated_at timestamptz not null default now()
);
alter table public.saly_knowledge enable row level security;
revoke all on public.saly_knowledge from anon, authenticated;

create table if not exists public.saly_usage (
  who  text not null,
  day  date not null default (now() at time zone 'Asia/Ho_Chi_Minh')::date,
  n    int  not null default 0,
  primary key (who, day)
);
alter table public.saly_usage enable row level security;
revoke all on public.saly_usage from anon, authenticated;

-- Lấy một lượt hỏi. Trả về số lượt còn lại sau lượt này, hoặc -1 nếu đã hết lượt hôm nay.
create or replace function public.saly_take_quota(p_who text, p_limit int)
returns int language plpgsql security definer set search_path = public as $$
declare d date := (now() at time zone 'Asia/Ho_Chi_Minh')::date; cur int;
begin
  insert into saly_usage(who, day, n) values (p_who, d, 0) on conflict do nothing;
  update saly_usage set n = n + 1 where who = p_who and day = d and n < p_limit returning n into cur;
  if cur is null then return -1; end if;
  return p_limit - cur;
end $$;
revoke all on function public.saly_take_quota(text, int) from public, anon, authenticated;

-- Dọn số đếm cũ hơn 30 ngày (gọi kèm mỗi lần nạp tư liệu).
delete from public.saly_usage where day < (now() at time zone 'Asia/Ho_Chi_Minh')::date - 30;

-- Hướng 3 · Hỏi chuyện: hồ sơ nhân vật hư cấu (nạp từ npc_personas.json). Chỉ hàm saly-ask đọc.
create table if not exists public.npc_persona (
  id          text primary key,
  name        text not null,
  npc_ids     text not null default '',
  now_text    text not null default '',
  role        text not null default '',
  personality text not null default '',
  speech      text not null default '',
  knows       text not null default '',
  approved    boolean not null default false,
  updated_at  timestamptz not null default now()
);
alter table public.npc_persona enable row level security;
revoke all on public.npc_persona from anon, authenticated;
