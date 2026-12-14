-- Chạy đoạn SQL này 1 lần trong Supabase Dashboard -> SQL Editor -> New query -> Run
-- Tạo bảng lưu tiến độ chơi RETURN 72 cho từng người dùng (dùng chung cho WebGL & App Android/iOS)

create table if not exists public.player_saves (
    user_id uuid primary key references auth.users(id) on delete cascade,
    email text not null,
    display_name text default '',
    provider text default 'mail',
    current_chapter text default 'Chương 1: Thành cổ Quảng Trị',
    last_scene_name text default 'GB_Walls_Prototype',
    checkpoint_id text default 'cong_thanh_quang_tri',
    player_pos_x real default 0,
    player_pos_y real default 0,
    player_pos_z real default 0,
    play_time_seconds real default 0,
    completed_quests text[] default '{}',
    login_count integer default 1,
    updated_at timestamptz default now()
);

-- Bật bảo mật Row Level Security (RLS): mỗi người chơi chỉ đọc/ghi được dữ liệu của chính mình
alter table public.player_saves enable row level security;

drop policy if exists "Users can read own save" on public.player_saves;
create policy "Users can read own save"
    on public.player_saves for select
    using (auth.uid() = user_id);

drop policy if exists "Users can insert own save" on public.player_saves;
create policy "Users can insert own save"
    on public.player_saves for insert
    with check (auth.uid() = user_id);

drop policy if exists "Users can update own save" on public.player_saves;
create policy "Users can update own save"
    on public.player_saves for update
    using (auth.uid() = user_id)
    with check (auth.uid() = user_id);
