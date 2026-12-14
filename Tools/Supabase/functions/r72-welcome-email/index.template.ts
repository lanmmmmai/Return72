// Hàm Supabase (Edge Function) gửi thư "Tài khoản đã được tạo" khi có tài khoản MỚI đăng ký bằng Google/Facebook.
// Được gọi từ trigger r72_on_auth_user_created trên bảng auth.users (xem deploy_welcome_email.py), không gọi từ game.
// File index.ts được tạo từ file này bởi deploy_welcome_email.py (chèn mẫu thư 07_chao_mung_tai_khoan_moi.html).
// Secrets cần có: R72_HOOK_SECRET (script tự đặt), GMAIL_USER và GMAIL_APP_PASSWORD (bạn tự đặt trong Dashboard).
import { SMTPClient } from "https://deno.land/x/denomailer@1.6.0/mod.ts";

const TEMPLATE_HTML: string = __TEMPLATE_HTML__;
const TEMPLATE_SUBJECT: string = __TEMPLATE_SUBJECT__;

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { "Content-Type": "application/json" } });

const esc = (s: string) =>
  s.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;").replace(/"/g, "&quot;").replace(/'/g, "&#39;");

Deno.serve(async (req) => {
  const secret = Deno.env.get("R72_HOOK_SECRET") ?? "";
  if (!secret || req.headers.get("x-r72-hook") !== secret) return json({ error: "forbidden" }, 403);

  let p: { email?: string; name?: string; provider?: string; created_at?: string; dry_run?: boolean };
  try { p = await req.json(); } catch { return json({ error: "bad json" }, 400); }

  const email = (p.email ?? "").trim().toLowerCase();
  if (!/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(email) || email.endsWith("@users.return72.app")) {
    return json({ skipped: "no deliverable email" });
  }
  const provider = p.provider === "facebook" ? "Facebook" : "Google";
  const name = (p.name ?? "").trim().slice(0, 60) || email.split("@")[0];
  const when = new Date(p.created_at ?? Date.now()).toLocaleString("vi-VN", {
    timeZone: "Asia/Ho_Chi_Minh", day: "2-digit", month: "2-digit", year: "numeric", hour: "2-digit", minute: "2-digit",
  });

  const fill = (t: string, html: boolean) => {
    const v = (s: string) => (html ? esc(s) : s.replace(/[\r\n]+/g, " "));
    return t.replaceAll("{{NAME}}", v(name)).replaceAll("{{EMAIL}}", v(email))
            .replaceAll("{{PROVIDER}}", v(provider)).replaceAll("{{CREATED_AT}}", v(when));
  };
  const html = fill(TEMPLATE_HTML, true);
  const subject = fill(TEMPLATE_SUBJECT, false);
  if (p.dry_run) return json({ dry_run: true, to: email, subject, html_length: html.length, unfilled: /\{\{[A-Z_]+\}\}/.test(html) });

  const user = (Deno.env.get("GMAIL_USER") ?? "").trim(), pass = (Deno.env.get("GMAIL_APP_PASSWORD") ?? "").replace(/\s+/g, "");
  if (!user || !pass) return json({ error: "missing GMAIL_USER / GMAIL_APP_PASSWORD secrets" }, 500);

  const client = new SMTPClient({
    connection: { hostname: "smtp.gmail.com", port: 465, tls: true, auth: { username: user, password: pass } },
  });
  try {
    await client.send({ from: `RETURN 72 <${user}>`, to: email, subject, html, content: "auto" });
  } catch (e) {
    return json({ error: "smtp failed", detail: String(e).slice(0, 300) }, 502);
  } finally {
    try { await client.close(); } catch (_) { /* kết nối chưa mở được */ }
  }
  return json({ sent: true, to: email });
});
