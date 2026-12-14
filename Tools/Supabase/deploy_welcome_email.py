#!/usr/bin/env python3
"""
Triển khai thư chào mừng tài khoản mới (Google/Facebook) lên Supabase.

  python3 Tools/Supabase/deploy_welcome_email.py          # triển khai + chạy thử không gửi (dry run)
  python3 Tools/Supabase/deploy_welcome_email.py status   # xem đã có secret Gmail chưa

Việc script làm:
  1. Dựng index.ts của hàm r72-welcome-email từ mẫu 07_chao_mung_tai_khoan_moi.html (Tools/EmailTemplates).
  2. Tạo khoá bí mật R72_HOOK_SECRET (lưu ~/.config/supabase/r72_hook_secret), đặt vào secrets của hàm và Vault của DB.
  3. Deploy hàm (verify_jwt = false, chỉ nhận khi có đúng khoá ở header x-r72-hook).
  4. Chạy welcome_email.sql: bảng r72_welcome_sent + trigger trên auth.users.
Cần Supabase access token sbp_... (SUPABASE_ACCESS_TOKEN hoặc ~/.config/supabase/token).
Secrets GMAIL_USER / GMAIL_APP_PASSWORD bạn tự thêm ở Dashboard → Edge Functions → Secrets (script không đụng tới mật khẩu).
"""
import importlib.util
import json
import os
import secrets
import sys
import urllib.error
import urllib.request
import uuid
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
REF = "zqwqtlhuovleggoqiode"
SLUG = "r72-welcome-email"
API = f"https://api.supabase.com/v1/projects/{REF}"
FUNC_DIR = HERE / "functions" / SLUG


def token():
    t = os.environ.get("SUPABASE_ACCESS_TOKEN", "").strip()
    if not t:
        p = Path("~/.config/supabase/token").expanduser()
        t = p.read_text().strip() if p.exists() else ""
    if not t.startswith("sbp_"):
        sys.exit("Thiếu Supabase access token sbp_... (SUPABASE_ACCESS_TOKEN hoặc ~/.config/supabase/token).")
    return t


def call(method, url, body=None, headers=None, raw=None):
    h = {"Authorization": f"Bearer {token()}"}
    data = raw
    if body is not None:
        data = json.dumps(body).encode("utf-8")
        h["Content-Type"] = "application/json"
    h.update(headers or {})
    req = urllib.request.Request(url, data=data, method=method, headers=h)
    try:
        with urllib.request.urlopen(req) as r:
            txt = r.read().decode("utf-8", "replace")
            return r.status, (json.loads(txt) if txt.strip().startswith(("{", "[")) else txt)
    except urllib.error.HTTPError as e:
        return e.code, e.read().decode("utf-8", "replace")[:600]


def sql(query):
    code, res = call("POST", f"{API}/database/query", {"query": query})
    if code >= 300:
        sys.exit(f"SQL lỗi (HTTP {code}): {res}")
    return res


def hook_secret():
    p = Path("~/.config/supabase/r72_hook_secret").expanduser()
    if p.exists():
        return p.read_text().strip()
    s = secrets.token_hex(32)
    p.parent.mkdir(parents=True, exist_ok=True)
    p.write_text(s)
    os.chmod(p, 0o600)
    return s


def build_index_ts():
    spec = importlib.util.spec_from_file_location("r72mail", ROOT / "EmailTemplates" / "return72_email.py")
    m = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(m)
    t = m.EXTRA["welcome"]
    src = (FUNC_DIR / "index.template.ts").read_text(encoding="utf-8")
    out = src.replace("__TEMPLATE_HTML__", json.dumps(m.render(t), ensure_ascii=False)) \
             .replace("__TEMPLATE_SUBJECT__", json.dumps(t["subject"], ensure_ascii=False))
    (FUNC_DIR / "index.ts").write_text(out, encoding="utf-8")
    return out


def deploy(index_ts):
    boundary = "----r72" + uuid.uuid4().hex
    meta = json.dumps({"entrypoint_path": "index.ts", "name": SLUG, "verify_jwt": False})
    parts = [
        f'--{boundary}\r\nContent-Disposition: form-data; name="metadata"\r\nContent-Type: application/json\r\n\r\n{meta}\r\n',
        f'--{boundary}\r\nContent-Disposition: form-data; name="file"; filename="index.ts"\r\nContent-Type: application/typescript\r\n\r\n',
    ]
    body = parts[0].encode() + parts[1].encode() + index_ts.encode("utf-8") + f"\r\n--{boundary}--\r\n".encode()
    code, res = call("POST", f"{API}/functions/deploy?slug={SLUG}", raw=body,
                     headers={"Content-Type": f"multipart/form-data; boundary={boundary}"})
    if code >= 300:
        sys.exit(f"Deploy hàm lỗi (HTTP {code}): {res}")
    return res


def secret_names():
    code, res = call("GET", f"{API}/secrets")
    return {s["name"] for s in res} if code < 300 and isinstance(res, list) else set()


def main():
    if len(sys.argv) > 1 and sys.argv[1] == "status":
        names = secret_names()
        for n in ("R72_HOOK_SECRET", "GMAIL_USER", "GMAIL_APP_PASSWORD"):
            print(f"{n:20s} {'có' if n in names else 'CHƯA CÓ'}")
        return

    hs = hook_secret()
    index_ts = build_index_ts()
    print("Đã dựng index.ts", len(index_ts), "ký tự")

    code, res = call("POST", f"{API}/secrets", [{"name": "R72_HOOK_SECRET", "value": hs}])
    if code >= 300:
        sys.exit(f"Đặt secret lỗi (HTTP {code}): {res}")
    print("Đã đặt secret R72_HOOK_SECRET cho hàm")

    sql("do $$ declare sid uuid; begin "
        "select id into sid from vault.secrets where name = 'r72_hook_secret'; "
        f"if sid is null then perform vault.create_secret('{hs}', 'r72_hook_secret'); "
        f"else perform vault.update_secret(sid, '{hs}'); end if; end $$;")
    print("Đã lưu khoá vào Vault của database")

    res = deploy(index_ts)
    print("Đã deploy hàm", SLUG, "phiên bản", res.get("version") if isinstance(res, dict) else res)

    sql((HERE / "welcome_email.sql").read_text(encoding="utf-8"))
    print("Đã tạo bảng r72_welcome_sent và trigger r72_welcome_after_signup")

    # Chạy thử không gửi thư
    req = urllib.request.Request(
        f"https://{REF}.supabase.co/functions/v1/{SLUG}", method="POST",
        data=json.dumps({"email": "kiemtra@example.com", "name": "Kiểm Tra", "provider": "google", "dry_run": True}).encode(),
        headers={"Content-Type": "application/json", "x-r72-hook": hs})
    try:
        with urllib.request.urlopen(req) as r:
            print("Chạy thử:", r.read().decode("utf-8"))
    except urllib.error.HTTPError as e:
        print("Chạy thử lỗi:", e.code, e.read().decode("utf-8", "replace")[:300])

    names = secret_names()
    missing = [n for n in ("GMAIL_USER", "GMAIL_APP_PASSWORD") if n not in names]
    if missing:
        print("CÒN THIẾU secret:", ", ".join(missing), "→ Dashboard → Edge Functions → Secrets")


if __name__ == "__main__":
    main()
