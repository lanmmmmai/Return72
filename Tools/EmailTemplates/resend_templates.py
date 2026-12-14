# Đẩy 6 mẫu mail RETURN 72 lên Resend → Templates (tạo mới hoặc cập nhật theo alias r72-*, rồi publish).
# Chạy trong thư mục Tools/EmailTemplates: python3 resend_templates.py

import json, sys, urllib.request, importlib.util
from pathlib import Path
spec = importlib.util.spec_from_file_location("m", "return72_email.py"); m = importlib.util.module_from_spec(spec); spec.loader.exec_module(m)
key = Path("~/.config/resend/key").expanduser().read_text().strip()
VARS = {"{{ .Token }}": "TOKEN", "{{ .ConfirmationURL }}": "CONFIRMATION_URL", "{{ .NewEmail }}": "NEW_EMAIL", "{{ .Email }}": "USER_EMAIL", "{{ .SiteURL }}": "SITE_URL"}
SAMPLE = {"TOKEN": "123456", "CONFIRMATION_URL": "https://example.com", "NEW_EMAIL": "moi@example.com", "USER_EMAIL": "nguoichoi@example.com", "SITE_URL": "https://example.com"}
def call(method, path, body=None):
    r = urllib.request.Request("https://api.resend.com" + path, method=method, data=json.dumps(body).encode() if body is not None else None,
        headers={"Authorization": f"Bearer {key}", "Content-Type": "application/json", "User-Agent": "return72-mail"})
    try:
        with urllib.request.urlopen(r) as resp: return json.load(resp)
    except urllib.error.HTTPError as e: return {"error": e.code, "body": e.read().decode()[:400]}
existing = {t["alias"]: t["id"] for t in call("GET", "/templates").get("data", [])}
for k, t in m.TEMPLATES.items():
    html, subj = m.render(t), t["subject"]
    used = []
    for sb, rv in VARS.items():
        if sb in html or sb in subj:
            html, subj = html.replace(sb, "{{{" + rv + "}}}"), subj.replace(sb, "{{{" + rv + "}}}"); used.append(rv)
    alias = "r72-" + k.replace("_", "-")
    NAMES = {"confirmation": "Xác nhận đăng ký", "recovery": "Đặt lại mật khẩu", "magic_link": "Mã đăng nhập",
             "email_change": "Đổi mail", "invite": "Mời tham gia", "reauthentication": "Xác minh lại"}
    body = {"name": "RETURN 72 · " + NAMES[k],
            "alias": alias, "subject": subj, "html": html,
            "variables": [{"key": v, "type": "string", "fallback_value": SAMPLE[v]} for v in used]}
    res = call("PATCH", f"/templates/{existing[alias]}", body) if alias in existing else call("POST", "/templates", body)
    tid = res.get("id") or existing.get(alias)
    pub = call("POST", f"/templates/{tid}/publish") if tid else {}
    print(alias, "|", tid, "|", res.get("error") or "ok", res.get("body", ""), "| publish:", pub.get("error") or "ok", pub.get("body", ""))
