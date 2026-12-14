-- Gửi thư chào mừng khi có tài khoản MỚI tạo bằng Google/Facebook (một lần cho mỗi tài khoản).
-- Trigger trên auth.users gọi hàm Supabase r72-welcome-email qua pg_net. Lỗi gửi thư không bao giờ chặn việc đăng ký.
create extension if not exists pg_net with schema extensions;

create table if not exists public.r72_welcome_sent (
  user_id uuid primary key,
  provider text,
  sent_at timestamptz not null default now()
);
alter table public.r72_welcome_sent enable row level security;
revoke all on public.r72_welcome_sent from anon, authenticated;

create or replace function public.r72_on_auth_user_created() returns trigger
language plpgsql security definer set search_path = public, extensions as $$
declare
  prov text := lower(coalesce(new.raw_app_meta_data->>'provider', ''));
  hook text;
begin
  if prov in ('google', 'facebook') and coalesce(new.email, '') <> '' then
    insert into public.r72_welcome_sent(user_id, provider) values (new.id, prov) on conflict do nothing;
    if found then
      select decrypted_secret into hook from vault.decrypted_secrets where name = 'r72_hook_secret' limit 1;
      perform net.http_post(
        url := 'https://zqwqtlhuovleggoqiode.supabase.co/functions/v1/r72-welcome-email',
        headers := jsonb_build_object('Content-Type', 'application/json', 'x-r72-hook', coalesce(hook, '')),
        body := jsonb_build_object(
          'email', new.email,
          'name', coalesce(new.raw_user_meta_data->>'full_name', new.raw_user_meta_data->>'name'),
          'provider', prov,
          'created_at', new.created_at));
    end if;
  end if;
  return new;
exception when others then
  raise warning 'r72 welcome mail skipped: %', sqlerrm;
  return new;
end $$;

revoke all on function public.r72_on_auth_user_created() from public, anon, authenticated;

drop trigger if exists r72_welcome_after_signup on auth.users;
create trigger r72_welcome_after_signup
  after insert on auth.users
  for each row execute function public.r72_on_auth_user_created();
