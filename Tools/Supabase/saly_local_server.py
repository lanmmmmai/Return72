#!/usr/bin/env python3
"""
Máy chủ giả lập "Hỏi Saly" để chạy thử game trên máy (không cần Supabase, không gọi DeepSeek).
Dùng CHÍNH hàm retrieve() trong functions/saly-ask/index.ts (chạy bằng JavaScriptCore có sẵn trên macOS),
trả lời ở chế độ "mock" (trích nguyên văn mục tư liệu khớp nhất).

  python3 Tools/Supabase/saly_local_server.py            # nghe ở http://127.0.0.1:8799/saly-ask
  (game) ... -r72salyurl http://127.0.0.1:8799/saly-ask
"""
import json
import os
import urllib.request
import subprocess
import tempfile
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

HERE = Path(__file__).resolve().parent
JSC = "/System/Library/Frameworks/JavaScriptCore.framework/Versions/Current/Helpers/jsc"
PORT = 8799
REAL = "https://zqwqtlhuovleggoqiode.supabase.co/functions/v1/saly-ask"
PUBLISHABLE = "sb_publishable_kV9Vr_EipjwPGP9ZV3SpVA_zoHBH_vT"


def answer(question, history):
    items = json.loads((HERE / "saly_knowledge.json").read_text(encoding="utf-8"))["items"]
    rows = [{"id": i["id"], "kind": i["kind"], "title": i["title"], "keywords": i["keywords"], "body": i["text"]}
            for i in items if i.get("approved")]
    js = (HERE / "functions" / "saly-ask" / "index.ts").read_text(encoding="utf-8")
    js += "\nvar rows=" + json.dumps(rows, ensure_ascii=False) + ";\nvar hits=retrieveWithHistory(" + json.dumps(question, ensure_ascii=False) + "," + json.dumps(history, ensure_ascii=False) + ",rows,5);\n"
    js += 'print(JSON.stringify(hits.length?{answer:mockAnswer(hits),sources:[hits[0].r.title],remaining:99,mode:"mock"}:{answer:NO_INFO,sources:[],remaining:99,mode:"no_info"}));\n'
    with tempfile.NamedTemporaryFile("w", suffix=".js", delete=False, encoding="utf-8") as f:
        f.write(js)
    out = subprocess.run([JSC, f.name], capture_output=True, text=True, timeout=10)
    Path(f.name).unlink(missing_ok=True)
    return json.loads(out.stdout.strip().splitlines()[-1])


class H(BaseHTTPRequestHandler):
    def _send(self, code, obj):
        b = json.dumps(obj, ensure_ascii=False).encode("utf-8")
        self.send_response(code)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Access-Control-Allow-Origin", "*")
        self.send_header("Access-Control-Allow-Headers", "authorization, apikey, content-type")
        self.send_header("Content-Length", str(len(b)))
        self.end_headers()
        self.wfile.write(b)

    def do_OPTIONS(self):
        self._send(204, {})

    def do_POST(self):
        try:
            p = json.loads(self.rfile.read(int(self.headers.get("Content-Length", 0))) or b"{}")
            q = str(p.get("question", "")).strip()[:300]
            if len(q) < 2:
                return self._send(400, {"error": "empty question"})
            npc = str(p.get("npc") or "").strip()
            if npc and os.environ.get("R72_FORWARD_NPC") == "1":
                # Chuyển câu hỏi nhân vật sang máy chủ thật (DeepSeek) để chụp ảnh minh hoạ; câu hỏi Saly vẫn giả lập.
                fwd = urllib.request.Request(REAL, method="POST", data=json.dumps(p).encode("utf-8"),
                                             headers={"Content-Type": "application/json", "apikey": PUBLISHABLE})
                with urllib.request.urlopen(fwd, timeout=40) as rr:
                    r = json.loads(rr.read().decode("utf-8"))
                print(f"[saly] (thật) {npc} hỏi: {q} → {r.get('mode')}", flush=True)
                return self._send(200, r)
            if npc:
                ps = json.loads((HERE / "npc_personas.json").read_text(encoding="utf-8"))["personas"]
                per = next((x for x in ps if x.get("approved") and npc in [t.strip() for t in x["npc_ids"].split(",")]), None)
                if not per:
                    return self._send(404, {"answer": "", "mode": "no_persona"})
                r = {"answer": f"({per['name']} lặng im một lúc.) Giờ chưa phải lúc nói nhiều. Làm xong việc đã, cậu ạ.",
                     "sources": [], "remaining": 99, "mode": "mock", "speaker": per["name"]}
            else:
                r = answer(q, [h for h in (p.get("history") or []) if h.get("q")][-2:])
            print(f"[saly] act={p.get('act')} era={p.get('era')} hỏi: {q} → {r['mode']} {r['sources']}", flush=True)
            self._send(200, r)
        except Exception as e:  # noqa: BLE001
            self._send(500, {"error": str(e)})

    def log_message(self, *a):
        pass


if __name__ == "__main__":
    print(f"Máy chủ Saly giả lập: http://127.0.0.1:{PORT}/saly-ask", flush=True)
    ThreadingHTTPServer(("127.0.0.1", PORT), H).serve_forever()
