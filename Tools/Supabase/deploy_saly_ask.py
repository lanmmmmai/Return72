#!/usr/bin/env python3
"""
Triển khai máy chủ "Hỏi Saly" (hàm Supabase saly-ask + bảng tư liệu) lên dự án Supabase của RETURN 72.

  python3 Tools/Supabase/deploy_saly_ask.py              # tạo bảng, nạp tư liệu, deploy hàm, hỏi thử 1 câu
  python3 Tools/Supabase/deploy_saly_ask.py knowledge    # chỉ nạp lại tư liệu (sau khi sửa saly_knowledge.json)
  python3 Tools/Supabase/deploy_saly_ask.py status       # xem đã có secret DEEPSEEK_API_KEY chưa
  python3 Tools/Supabase/deploy_saly_ask.py ask "Câu hỏi"  # hỏi thử như người chơi (khách)
  python3 Tools/Supabase/deploy_saly_ask.py talk NPC_Toan "Câu hỏi"  # hỏi chuyện một nhân vật

Cần Supabase access token sbp_... (SUPABASE_ACCESS_TOKEN hoặc ~/.config/supabase/token).
Key DeepSeek KHÔNG đi qua script này: bạn tự thêm secret DEEPSEEK_API_KEY ở
Dashboard → Edge Functions → Secrets. Chưa có key thì hàm chạy chế độ "mock" (trích nguyên văn tư liệu).
"""
import json
import sys
import urllib.error
import urllib.request
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
sys.path.insert(0, str(HERE))
import deploy_welcome_email as base  # dùng lại token(), call(), sql(), API, REF  # noqa: E402

SLUG = "saly-ask"
FUNC_DIR = HERE / "functions" / SLUG
PUBLISHABLE = "sb_publishable_kV9Vr_EipjwPGP9ZV3SpVA_zoHBH_vT"  # khoá công khai, đã có sẵn trong game


def q(s):
    return "'" + str(s).replace("'", "''") + "'"


def load_knowledge():
    items = json.loads((HERE / "saly_knowledge.json").read_text(encoding="utf-8"))["items"]
    ids = [i["id"] for i in items]
    if len(ids) != len(set(ids)):
        sys.exit("Trùng id trong saly_knowledge.json")
    values = ",\n".join(
        f"({q(i['id'])},{q(i['kind'])},{q(i['title'])},{q(i.get('keywords',''))},{q(i['text'])},"
        f"{q(i.get('source',''))},{q(i.get('check',''))},{'true' if i.get('approved') else 'false'},now())"
        for i in items)
    base.sql(
        "insert into public.saly_knowledge (id,kind,title,keywords,body,source,check_note,approved,updated_at) values\n"
        + values +
        "\non conflict (id) do update set kind=excluded.kind,title=excluded.title,keywords=excluded.keywords,"
        "body=excluded.body,source=excluded.source,check_note=excluded.check_note,approved=excluded.approved,"
        "updated_at=now();\n"
        "delete from public.saly_knowledge where id not in (" + ",".join(q(i) for i in ids) + ");")
    n = sum(1 for i in items if i.get("approved"))
    print(f"Đã nạp {len(items)} mục tư liệu ({n} mục đã duyệt, Saly được dùng)")
    # Bản đóng gói trong game (trả lời khi mất mạng) — cần build lại game để cập nhật.
    dst = ROOT.parent / "Assets" / "_RETURN72" / "Resources" / "Saly" / "saly_knowledge.json"
    dst.parent.mkdir(parents=True, exist_ok=True)
    dst.write_text((HERE / "saly_knowledge.json").read_text(encoding="utf-8"), encoding="utf-8")
    print("Đã chép tư liệu vào game:", dst.relative_to(ROOT.parent))


def load_personas():
    ps = json.loads((HERE / "npc_personas.json").read_text(encoding="utf-8"))["personas"]
    values = ",\n".join(
        f"({q(p['id'])},{q(p['name'])},{q(p['npc_ids'])},{q(p['now'])},{q(p['role'])},{q(p['personality'])},"
        f"{q(p['speech'])},{q(p['knows'])},{'true' if p.get('approved') else 'false'},now())" for p in ps)
    base.sql(
        "insert into public.npc_persona (id,name,npc_ids,now_text,role,personality,speech,knows,approved,updated_at) values\n"
        + values +
        "\non conflict (id) do update set name=excluded.name,npc_ids=excluded.npc_ids,now_text=excluded.now_text,"
        "role=excluded.role,personality=excluded.personality,speech=excluded.speech,knows=excluded.knows,"
        "approved=excluded.approved,updated_at=now();\n"
        "delete from public.npc_persona where id not in (" + ",".join(q(p["id"]) for p in ps) + ");")
    print(f"Đã nạp {len(ps)} hồ sơ nhân vật ({sum(1 for p in ps if p.get('approved'))} đã duyệt)")
    dst = ROOT.parent / "Assets" / "_RETURN72" / "Resources" / "Saly" / "npc_personas.json"
    dst.write_text((HERE / "npc_personas.json").read_text(encoding="utf-8"), encoding="utf-8")


def deploy():
    src = (FUNC_DIR / "index.ts").read_text(encoding="utf-8")
    boundary = "----r72saly"
    meta = json.dumps({"entrypoint_path": "index.ts", "name": SLUG, "verify_jwt": False})
    body = (f'--{boundary}\r\nContent-Disposition: form-data; name="metadata"\r\nContent-Type: application/json\r\n\r\n{meta}\r\n'
            f'--{boundary}\r\nContent-Disposition: form-data; name="file"; filename="index.ts"\r\nContent-Type: application/typescript\r\n\r\n'
            ).encode() + src.encode("utf-8") + f"\r\n--{boundary}--\r\n".encode()
    code, res = base.call("POST", f"{base.API}/functions/deploy?slug={SLUG}", raw=body,
                          headers={"Content-Type": f"multipart/form-data; boundary={boundary}"})
    if code >= 300:
        sys.exit(f"Deploy hàm lỗi (HTTP {code}): {res}")
    print("Đã deploy hàm", SLUG, "phiên bản", res.get("version") if isinstance(res, dict) else res)


def ask(question, npc=""):
    req = urllib.request.Request(
        f"https://{base.REF}.supabase.co/functions/v1/{SLUG}", method="POST",
        data=json.dumps({"question": question, "act": 3 if npc else 1, "era": "War1972", "npc": npc}).encode("utf-8"),
        headers={"Content-Type": "application/json", "apikey": PUBLISHABLE})
    try:
        with urllib.request.urlopen(req, timeout=40) as r:
            d = json.loads(r.read().decode("utf-8"))
    except urllib.error.HTTPError as e:
        print("Lỗi", e.code, e.read().decode("utf-8", "replace")[:400])
        return
    print(f"Hỏi{(' ' + d.get('speaker', npc)) if npc else ''}: {question}\n[{d.get('mode')}] còn {d.get('remaining')} lượt · nguồn: {', '.join(d.get('sources', []))}\n{d.get('speaker') or 'Saly'}: {d.get('answer')}\n")


def has_key():
    code, res = base.call("GET", f"{base.API}/secrets")
    return code < 300 and isinstance(res, list) and any(s.get("name") == "DEEPSEEK_API_KEY" for s in res)


def main():
    cmd = sys.argv[1] if len(sys.argv) > 1 else "all"
    if cmd == "status":
        print("DEEPSEEK_API_KEY:", "có" if has_key() else "CHƯA CÓ → Dashboard → Edge Functions → Secrets")
        return
    if cmd == "ask":
        ask(" ".join(sys.argv[2:]) or "Thành cổ Quảng Trị bị đánh bao nhiêu ngày?")
        return
    if cmd == "talk":   # talk NPC_Toan "câu hỏi"
        ask(" ".join(sys.argv[3:]) or "Anh quê ở đâu?", npc=sys.argv[2])
        return
    if cmd == "knowledge":
        load_knowledge()
        load_personas()
        return
    base.sql((HERE / "saly_ask.sql").read_text(encoding="utf-8"))
    print("Đã tạo bảng saly_knowledge, saly_usage và hàm saly_take_quota")
    load_knowledge()
    load_personas()
    deploy()
    ask("Thành cổ Quảng Trị bị đánh bao nhiêu ngày?")
    if not has_key():
        print("CHƯA CÓ secret DEEPSEEK_API_KEY → Saly đang trả lời ở chế độ mock (trích tư liệu).")


if __name__ == "__main__":
    main()
