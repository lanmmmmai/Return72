#!/usr/bin/env python3
"""
Mẫu mail tài khoản RETURN 72 cho Supabase Auth.

  python3 Tools/EmailTemplates/return72_email.py build      # tạo các file .html để xem trước
  python3 Tools/EmailTemplates/return72_email.py templates  # chỉ đẩy tiêu đề + mẫu mail lên Supabase
  python3 Tools/EmailTemplates/return72_email.py apply      # đẩy SMTP Resend + mẫu mail (cần tên miền riêng)

Đang dùng Gmail SMTP (nhập tay trong Supabase → Authentication → Emails → SMTP Settings), nên chỉ chạy `templates`.
Gói miễn phí của Supabase chỉ nhận mẫu mail khi đã bật SMTP riêng.

`apply` cần:
  - Resend API key:   biến RESEND_API_KEY hoặc file ~/.config/resend/key
  - Supabase personal access token (sbp_...): biến SUPABASE_ACCESS_TOKEN hoặc file ~/.config/supabase/token
    (tạo ở https://supabase.com/dashboard/account/tokens)
  - Tên miền gửi thư đã xác minh trên Resend (mặc định giatky.site, đổi bằng biến RETURN72_MAIL_DOMAIN)

Biến của Supabase dùng trong mẫu: {{ .Token }} (mã OTP 6 số), {{ .ConfirmationURL }}, {{ .Email }}, {{ .NewEmail }}.
"""
import json
import os
import sys
import urllib.request
from pathlib import Path

HERE = Path(__file__).resolve().parent
PROJECT_REF = "zqwqtlhuovleggoqiode"
MAIL_DOMAIN = os.environ.get("RETURN72_MAIL_DOMAIN", "giatky.site")
SENDER_EMAIL = f"no-reply@{MAIL_DOMAIN}"
SENDER_NAME = "RETURN 72"
GAME_URL = os.environ.get("RETURN72_GAME_URL", "https://lanmmmmai.itch.io/return-72")  # trang chơi bản web trên itch.io

# Bố cục theo mẫu thư xác nhận: đầu thư logo + nhãn bên phải có vạch màu, khối xám có biểu tượng và tiêu đề,
# danh sách thông tin, khối xám hai cột, nút, ghi chú gạch đầu dòng, chân thư xám. Màu theo game: xanh rêu + vàng đồng.
# Màu gốc của game (giao diện trong game): nền xanh rêu tối, viền kim loại, chữ vàng đồng.
BG = "#141816"          # nền ngoài cùng
CARD = "#1f2523"        # thân thư
ACCENT = "#556B2F"      # xanh rêu quân phục (vạch, nút)
ACCENT_DARK = "#d9bf80" # chữ mã OTP
GOLD = "#d9bf80"        # vàng đồng
INK = "#e8e5da"         # chữ chính
TEXT = "#e8e5da"
MUTED = "#9a9a92"
SOFT = "#2a302d"        # khối nổi (thay cho khối xám nhạt)
LINE = "#4a4e47"
OK = "#4f8f3a"
CODE_BG = "#0e1110"
FONT = "Arial,Helvetica,sans-serif"
# Logo game (assets/return72_logo_mail.png, cắt từ Assets/Resources/RETURN72_Logo.png) phải nằm ở link công khai
# vì Gmail không hiện ảnh nhúng. Mặc định: bucket công khai "email-assets" trên Supabase Storage.
LOGO_URL = os.environ.get("RETURN72_LOGO_URL",
    f"https://zqwqtlhuovleggoqiode.supabase.co/storage/v1/object/public/email-assets/return72_logo_mail.png")

LAYOUT = """<!DOCTYPE html>
<html lang="vi">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<meta name="color-scheme" content="dark light">
<meta name="supported-color-schemes" content="dark light">
<title>__TITLE__</title>
</head>
<body style="margin:0;padding:0;background:__BG__;">
<div style="display:none;max-height:0;overflow:hidden;opacity:0;">__PREHEADER__</div>
<table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="background:__BG__;">
<tr><td align="center" style="padding:24px 12px;">
<table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="max-width:600px;font-family:__FONT__;background:__CARD__;border:1px solid __LINE__;">
__ROWS__
</table>
</td></tr>
</table>
</body>
</html>
"""


def esc_row(inner, style=""):
    return f'<tr><td style="{style}">{inner}</td></tr>\n'


def header(label, value):
    return (
        '<tr><td><table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0"><tr>'
        f'<td valign="bottom" style="padding:0 24px 10px;font-family:{FONT};">'
        f'<img src="{LOGO_URL}" width="150" height="87" alt="RETURN 72" '
        f'style="display:block;width:150px;height:auto;border:0;outline:none;font-size:22px;font-weight:bold;color:{ACCENT};"></td>'
        f'<td align="right" valign="bottom" style="padding:0 24px 10px;font-family:{FONT};">'
        f'<div style="font-size:12px;color:{MUTED};padding-bottom:4px;">{label}</div>'
        f'<div style="font-size:14px;font-weight:bold;color:{INK};">{value}</div></td>'
        '</tr><tr>'
        f'<td style="font-size:0;line-height:0;height:16px;border-bottom:1px solid {LINE};">&nbsp;</td>'
        f'<td style="font-size:0;line-height:0;height:16px;background:{ACCENT};">&nbsp;</td>'
        '</tr></table></td></tr>\n'
    )


def hero(icon, title, lines, code_label=None):
    code = ""
    if code_label:
        code = (
            f'<div style="font-size:13px;color:{MUTED};padding:18px 0 8px;">{code_label}</div>'
            f'<div><span style="display:inline-block;background:{CODE_BG};border:2px dashed {GOLD};border-radius:8px;'
            f'padding:12px 24px;font-family:\'Courier New\',Courier,monospace;font-size:34px;font-weight:bold;'
            f'letter-spacing:10px;color:{ACCENT_DARK};">{{{{ .Token }}}}</span></div>'
        )
    sub = "".join(f'<div style="font-size:13px;line-height:22px;color:{TEXT};">{l}</div>' for l in lines)
    return esc_row(
        f'<table role="presentation" align="center" cellpadding="0" cellspacing="0" border="0"><tr>'
        f'<td align="center" valign="middle" width="64" height="64" style="width:64px;height:64px;border-radius:32px;'
        f'background:{OK if icon == "&#10003;" else ACCENT};color:#FFFFFF;font-size:34px;font-weight:bold;'
        f'font-family:{FONT};line-height:64px;">{icon}</td></tr></table>'
        f'<div style="font-size:24px;font-weight:bold;color:{GOLD};padding:22px 0 12px;">{title}</div>'
        f'{sub}{code}',
        f"background:{SOFT};padding:36px 24px 34px;text-align:center;font-family:{FONT};",
    )


def info(heading, rows, total=None):
    out = (f'<div style="font-size:13px;font-weight:bold;letter-spacing:2px;color:{TEXT};padding-bottom:10px;">'
           f'{heading}</div><table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0">')
    for i, (name, sub, label, value) in enumerate(rows):
        line = f"border-bottom:1px solid {LINE};" if i < len(rows) - 1 else ""
        out += (
            f'<tr><td valign="top" style="padding:12px 0;{line}font-family:{FONT};">'
            f'<div style="font-size:14px;font-weight:bold;color:{MUTED};text-transform:uppercase;">{name}</div>'
            f'<div style="font-size:11px;color:{MUTED};padding-top:6px;">{sub}</div></td>'
            f'<td align="right" valign="top" style="padding:12px 0;{line}font-family:{FONT};">'
            f'<div style="font-size:11px;color:{MUTED};">{label}</div>'
            f'<div style="font-size:14px;font-weight:bold;color:{TEXT};padding-top:8px;">{value}</div></td></tr>'
        )
    out += "</table>"
    if total:
        out += (f'<div style="border-top:1px solid {LINE};margin-top:12px;padding-top:16px;text-align:right;'
                f'font-size:17px;font-weight:bold;color:{INK};">{total}</div>')
    return esc_row(out, f"padding:18px 24px 18px;font-family:{FONT};")


def two_col(left_title, left_lines, right_title, right_lines):
    def col(title, lines):
        body = "".join(f'<div style="font-size:12px;line-height:17px;color:{INK};padding-top:10px;">{l}</div>' for l in lines)
        return f'<div style="font-size:12px;font-weight:bold;color:{INK};">{title}</div>{body}'
    return esc_row(
        '<table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0"><tr>'
        f'<td valign="top" width="50%" style="padding-right:12px;font-family:{FONT};">{col(left_title, left_lines)}</td>'
        f'<td valign="top" width="50%" style="padding-left:12px;font-family:{FONT};">{col(right_title, right_lines)}</td>'
        '</tr></table>',
        f"background:{SOFT};padding:22px 24px 24px;",
    )


def button(text, url="{{ .ConfirmationURL }}"):
    return esc_row(
        f'<a href="{url}" style="display:inline-block;background:{ACCENT};border-radius:3px;padding:12px 28px;'
        f'font-size:18px;font-weight:bold;color:#FFFFFF;text-decoration:none;font-family:{FONT};">{text}</a>'
        f'<div style="font-size:11px;color:{MUTED};padding-top:10px;">Nút không bấm được? Mở link: '
        f'<a href="{url}" style="color:{ACCENT};word-break:break-all;">{url}</a></div>',
        f"padding:20px 24px 22px;text-align:center;border-bottom:1px solid {LINE};",
    )


def note(text):
    """Dòng nhắc chính giữa thay cho nút ở các thư chỉ có mã (game nhận mã, không mở link)."""
    return esc_row(
        f'<span style="display:inline-block;border:2px solid {GOLD};border-radius:3px;padding:10px 26px;'
        f'font-size:16px;font-weight:bold;color:{GOLD};font-family:{FONT};">&#9654;&nbsp;{text}</span>',
        f"padding:22px 24px 22px;text-align:center;border-bottom:1px solid {LINE};",
    )


def bullets(title, items):
    li = "".join(f'<div style="font-size:12px;line-height:18px;color:{INK};padding-top:8px;">&bull; {i}</div>' for i in items)
    return esc_row(f'<div style="font-size:14px;font-weight:bold;color:{INK};padding-bottom:6px;">{title}</div>{li}',
                   f"padding:24px 24px 28px;font-family:{FONT};")


def footer(footnote):
    return esc_row(
        f'<div style="font-size:16px;font-weight:bold;letter-spacing:1px;color:{GOLD};">RETURN 72</div>'
        f'<div style="font-size:12px;line-height:20px;color:{MUTED};padding-top:14px;">'
        '81 ngày đêm Thành cổ Quảng Trị &middot; 28/6 &ndash; 16/9/1972</div>'
        f'<div style="font-size:12px;color:{MUTED};padding-top:18px;">&copy; 2026 RETURN 72. Đồ án trò chơi.</div>'
        f'<div style="font-size:12px;line-height:20px;color:{MUTED};padding-top:18px;">'
        'Thư được gửi tự động, vui lòng không trả lời.</div>'
        f'<div style="font-size:10px;line-height:15px;color:#77786f;padding-top:14px;">{footnote}</div>',
        f"background:{SOFT};border-top:1px solid {LINE};padding:28px 24px 26px;text-align:center;font-family:{FONT};",
    )


SAFETY = ["Không chia sẻ mã cho bất kỳ ai, kể cả người tự nhận là đội ngũ RETURN 72.",
          "Mã chỉ dùng một lần và hết hạn sau ít phút.",
          "Nếu mã hết hạn, bấm <b>Gửi lại mã</b> trong game để nhận mã mới."]
ABOUT = ["Hành trình bốn hồi qua hai thời không: hôm nay và mùa hè năm 1972.",
         "Thu thập kỷ vật, mở khóa danh hiệu và cấp bậc chiến sĩ.",
         "Tưởng nhớ những người đã ngã xuống tại Thành cổ Quảng Trị."]
ACC = "{{ .Email }}"
PENDING = f'<span style="color:{GOLD};">Đang chờ xác nhận</span>'


def otp_steps(where):
    return [f"1. Mở RETURN 72 trên máy của bạn.", f"2. Vào màn hình <b>{where}</b>.", "3. Nhập 6 chữ số ở trên rồi bấm <b>Xác nhận</b>."]


# key = tên mẫu trong Supabase (mailer_templates_<key>_content / mailer_subjects_<key>)
TEMPLATES = {
    "confirmation": {
        "file": "01_xac_nhan_dang_ky.html",
        "label": "Xác nhận đăng ký (Confirm signup)",
        "subject": "{{ .Token }} là mã xác nhận tài khoản RETURN 72",
        "preheader": "Nhập mã 6 số vào game để hoàn tất đăng ký.",
        "rows": header("Loại thư", "#DANG-KY")
                + hero("&#10003;", "Tài khoản đã được tạo", [f"Tài khoản: {ACC}", "Còn một bước: nhập mã dưới đây vào game"], "Mã xác nhận của bạn")
                + info("THÔNG TIN TÀI KHOẢN", [
                    ("Tài khoản", "Đăng ký bằng email", "Email", ACC),
                    ("Nhân vật", "Đặt tên sau khi vào game", "Tên mặc định", "Hải"),
                    ("Mã xác nhận", "6 chữ số, dùng một lần", "Trạng thái", PENDING)],
                    "Bước tiếp theo: nhập mã trong game")
                + two_col("CÁCH NHẬP MÃ", otp_steps("Mã xác nhận"),
                          "SAU KHI XÁC NHẬN", ["Vào sảnh chờ và chọn tên nhân vật.", "Bắt đầu Hồi 1 bằng nút <b>VÀO TRẬN</b>.",
                                               f'Trạng thái: <span style="color:{OK};">Sẵn sàng nhập ngũ</span>'])
                + note("Mở game và nhập mã")
                + bullets("Lưu ý bảo mật", SAFETY)
                + bullets("Về RETURN 72", ABOUT)
                + footer("Nếu bạn không đăng ký RETURN 72, hãy bỏ qua thư này, sẽ không có tài khoản nào được kích hoạt."),
    },
    "recovery": {
        "file": "02_dat_lai_mat_khau.html",
        "label": "Đặt lại mật khẩu (Reset password)",
        "subject": "{{ .Token }} là mã đặt lại mật khẩu RETURN 72",
        "preheader": "Dùng mã 6 số để đặt mật khẩu mới.",
        "rows": header("Loại thư", "#MAT-KHAU")
                + hero("&#9873;", "Yêu cầu đặt lại mật khẩu", [f"Tài khoản: {ACC}", "Nhập mã dưới đây để đặt mật khẩu mới"], "Mã đặt lại mật khẩu")
                + info("THÔNG TIN YÊU CẦU", [
                    ("Tài khoản", "Yêu cầu đặt lại mật khẩu", "Email", ACC),
                    ("Mã đặt lại", "6 chữ số, dùng một lần", "Trạng thái", PENDING)],
                    "Bước tiếp theo: nhập mã và mật khẩu mới")
                + two_col("CÁCH ĐẶT LẠI", otp_steps("Quên mật khẩu"),
                          "KHÔNG PHẢI BẠN?", ["Bỏ qua thư này, mật khẩu hiện tại vẫn giữ nguyên.",
                                              f'Trạng thái: <span style="color:{OK};">Tài khoản an toàn</span>'])
                + note("Mở game và nhập mã")
                + bullets("Lưu ý bảo mật", SAFETY)
                + footer("Thư này được gửi vì có yêu cầu đặt lại mật khẩu cho tài khoản RETURN 72 của bạn."),
    },
    "magic_link": {
        "file": "03_ma_dang_nhap.html",
        "label": "Mã đăng nhập (Magic link)",
        "subject": "{{ .Token }} là mã đăng nhập RETURN 72",
        "preheader": "Mã đăng nhập một lần cho RETURN 72.",
        "rows": header("Loại thư", "#DANG-NHAP")
                + hero("&#9733;", "Mã đăng nhập một lần", [f"Tài khoản: {ACC}", "Đăng nhập không cần mật khẩu"], "Mã đăng nhập")
                + info("THÔNG TIN ĐĂNG NHẬP", [
                    ("Tài khoản", "Đăng nhập bằng mã", "Email", ACC),
                    ("Mã đăng nhập", "6 chữ số, dùng một lần", "Trạng thái", PENDING)],
                    "Bước tiếp theo: nhập mã trong game")
                + two_col("CÁCH ĐĂNG NHẬP", otp_steps("Đăng nhập"),
                          "KHÔNG PHẢI BẠN?", ["Bỏ qua thư này, không ai đăng nhập được nếu không có mã.",
                                              f'Trạng thái: <span style="color:{OK};">Tài khoản an toàn</span>'])
                + note("Mở game và nhập mã")
                + bullets("Lưu ý bảo mật", SAFETY)
                + footer("Thư này được gửi vì có yêu cầu đăng nhập vào tài khoản RETURN 72 của bạn."),
    },
    "email_change": {
        "file": "04_doi_mail.html",
        "label": "Đổi địa chỉ mail (Change email address)",
        "subject": "Xác nhận đổi mail tài khoản RETURN 72",
        "preheader": "Xác nhận địa chỉ mail mới cho tài khoản RETURN 72.",
        "rows": header("Loại thư", "#DOI-EMAIL")
                + hero("&#9993;", "Xác nhận đổi địa chỉ mail", ["Nhập mã dưới đây để dùng địa chỉ mail mới"], "Mã xác nhận mail mới")
                + info("THÔNG TIN THAY ĐỔI", [
                    ("Mail hiện tại", "Sẽ không dùng để đăng nhập nữa", "Email cũ", ACC),
                    ("Mail mới", "Dùng để đăng nhập sau khi xác nhận", "Email mới", "{{ .NewEmail }}"),
                    ("Mã xác nhận", "6 chữ số, dùng một lần", "Trạng thái", PENDING)],
                    "Bước tiếp theo: nhập mã trong game")
                + two_col("CÁCH XÁC NHẬN", otp_steps("Đổi email"),
                          "KHÔNG PHẢI BẠN?", ["Bỏ qua thư và đổi mật khẩu ngay để bảo vệ tài khoản."])
                + note("Mở game và nhập mã")
                + bullets("Lưu ý bảo mật", SAFETY)
                + footer("Thư này được gửi vì có yêu cầu đổi địa chỉ mail của tài khoản RETURN 72."),
    },
    "invite": {
        "file": "05_moi_tham_gia.html",
        "label": "Mời tham gia (Invite user)",
        "subject": "Bạn được mời tham gia RETURN 72",
        "preheader": "Nhận lời mời và tạo tài khoản RETURN 72.",
        "rows": header("Loại thư", "#LOI-MOI")
                + hero("&#9733;", "Bạn được mời vào tiểu đội", [f"Gửi tới: {ACC}", "Nhận lời mời để tạo tài khoản RETURN 72"])
                + info("THÔNG TIN LỜI MỜI", [
                    ("Người nhận", "Tài khoản sẽ được tạo bằng mail này", "Email", ACC),
                    ("Trò chơi", "Thành cổ Quảng Trị, 1972", "Thể loại", "Phiêu lưu lịch sử"),
                    ("Lời mời", "Dùng một lần", "Trạng thái", f'<span style="color:{GOLD};">Đang chờ nhận</span>')],
                    "Bước tiếp theo: bấm nhận lời mời")
                + two_col("SAU KHI NHẬN", ["1. Đặt mật khẩu cho tài khoản.", "2. Mở RETURN 72 và đăng nhập.", "3. Chọn tên nhân vật và vào trận."],
                          "KHÔNG BIẾT LỜI MỜI NÀY?", ["Bỏ qua thư, sẽ không có tài khoản nào được tạo."])
                + button("Nhận lời mời")
                + bullets("Về RETURN 72", ABOUT)
                + footer("Thư này được gửi vì có người mời bạn tham gia RETURN 72."),
    },
    "reauthentication": {
        "file": "06_xac_minh_lai.html",
        "label": "Xác minh lại (Reauthentication)",
        "subject": "{{ .Token }} là mã xác minh RETURN 72",
        "preheader": "Xác minh lại trước khi thay đổi thông tin quan trọng.",
        "rows": header("Loại thư", "#XAC-MINH")
                + hero("&#9873;", "Xác minh danh tính", [f"Tài khoản: {ACC}", "Cần xác minh trước khi đổi thông tin quan trọng"], "Mã xác minh")
                + info("THÔNG TIN XÁC MINH", [
                    ("Tài khoản", "Thay đổi thông tin quan trọng", "Email", ACC),
                    ("Mã xác minh", "6 chữ số, dùng một lần", "Trạng thái", PENDING)],
                    "Bước tiếp theo: nhập mã trong game")
                + two_col("CÁCH XÁC MINH", otp_steps("Xác minh"),
                          "KHÔNG PHẢI BẠN?", ["Đổi mật khẩu ngay để bảo vệ tài khoản."])
                + note("Mở game và nhập mã")
                + bullets("Lưu ý bảo mật", SAFETY)
                + footer("Thư này được gửi vì có yêu cầu thay đổi thông tin quan trọng của tài khoản RETURN 72."),
    },
}


# Thư không thuộc Supabase Auth: do hàm Supabase "r72-welcome-email" gửi khi có tài khoản MỚI tạo bằng Google/Facebook.
# Biến thay khi gửi: {{NAME}}, {{EMAIL}}, {{PROVIDER}} (Google/Facebook), {{CREATED_AT}}.
EXTRA = {
    "welcome": {
        "file": "07_chao_mung_tai_khoan_moi.html",
        "label": "Chào mừng tài khoản mới (Google/Facebook)",
        "subject": "Chào mừng {{NAME}} đến với RETURN 72",
        "preheader": "Tài khoản RETURN 72 của bạn đã được tạo bằng {{PROVIDER}}.",
        "rows": header("Loại thư", "#TAI-KHOAN-MOI")
                + hero("&#10003;", "Tài khoản đã được tạo", ["Xin chào <b>{{NAME}}</b>", "Bạn đã đăng ký RETURN 72 bằng {{PROVIDER}}"])
                + info("THÔNG TIN TÀI KHOẢN", [
                    ("Tài khoản", "Đăng nhập bằng {{PROVIDER}}", "Email", "{{EMAIL}}"),
                    ("Nhân vật", "Đặt tên khi vào sảnh chờ", "Trạng thái", f'<span style="color:{OK};">Sẵn sàng nhập ngũ</span>'),
                    ("Ngày tạo", "Giờ Việt Nam", "Thời điểm", "{{CREATED_AT}}")],
                    "Bước tiếp theo: vào sảnh và chọn tên nhân vật")
                + two_col("LẦN SAU ĐĂNG NHẬP", ["Bấm nút <b>Đăng nhập {{PROVIDER}}</b> trong game.", "Không cần mật khẩu riêng cho RETURN 72."],
                          "KHÔNG PHẢI BẠN?", ["Có người đã dùng tài khoản {{PROVIDER}} của bạn để vào game.", "Hãy đổi mật khẩu {{PROVIDER}} ngay."])
                + button("&#9654;&nbsp;Mở game và vào trận", GAME_URL)
                + bullets("Về RETURN 72", ABOUT)
                + footer("Thư này chỉ gửi một lần, khi tài khoản RETURN 72 được tạo bằng {{PROVIDER}}."),
    },
}


def render(t):
    html = LAYOUT
    for k, v in {"__TITLE__": t["label"], "__PREHEADER__": t["preheader"], "__ROWS__": t["rows"], "__FONT__": FONT,
                 "__BG__": BG, "__CARD__": CARD, "__LINE__": LINE}.items():
        html = html.replace(k, v)
    return html


def build():
    for t in list(TEMPLATES.values()) + list(EXTRA.values()):
        (HERE / t["file"]).write_text(render(t), encoding="utf-8")
        print("Đã tạo", t["file"], "-", t["subject"])
    # Bản xem trước điền sẵn dữ liệu mẫu
    preview = HERE / "preview"
    preview.mkdir(exist_ok=True)
    for t in list(TEMPLATES.values()) + list(EXTRA.values()):
        html = render(t)
        for k, v in {"{{ .Token }}": "482913", "{{ .Email }}": "chiensi@example.com",
                     "{{ .NewEmail }}": "moi@example.com", "{{ .ConfirmationURL }}": "https://example.com/xac-nhan",
                     "{{NAME}}": "Nguyễn Văn Hải", "{{EMAIL}}": "chiensi@gmail.com", "{{PROVIDER}}": "Google",
                     "{{CREATED_AT}}": "26/11/2026 16:45",
                     LOGO_URL: "../assets/return72_logo_mail.png"}.items():
            html = html.replace(k, v)
        (preview / t["file"]).write_text(html, encoding="utf-8")


def read_secret(env, path):
    v = os.environ.get(env, "").strip()
    if not v:
        p = Path(path).expanduser()
        if p.exists():
            v = p.read_text().strip()
    return v


RESEND_DOMAIN_ID = "a5c0c433-8d12-4b36-8bb9-9eac91c8edd4"


def resend_domain_status(resend_key):
    req = urllib.request.Request(f"https://api.resend.com/domains/{RESEND_DOMAIN_ID}",
                                 headers={"Authorization": f"Bearer {resend_key}", "User-Agent": "return72-mail"})
    try:
        with urllib.request.urlopen(req) as resp:
            return json.load(resp).get("status", "unknown")
    except Exception as e:
        return f"error: {e}"


def apply(with_smtp=True):
    resend_key = read_secret("RESEND_API_KEY", "~/.config/resend/key")
    sb_token = read_secret("SUPABASE_ACCESS_TOKEN", "~/.config/supabase/token")
    if with_smtp and not resend_key:
        sys.exit("Thiếu Resend API key (RESEND_API_KEY hoặc ~/.config/resend/key).")
    if not sb_token.startswith("sbp_"):
        sys.exit("Thiếu Supabase access token sbp_... (SUPABASE_ACCESS_TOKEN hoặc ~/.config/supabase/token).\n"
                 "Tạo ở https://supabase.com/dashboard/account/tokens")

    if not with_smtp:
        cur = urllib.request.Request(f"https://api.supabase.com/v1/projects/{PROJECT_REF}/config/auth",
                                     headers={"Authorization": f"Bearer {sb_token}"})
        with urllib.request.urlopen(cur) as resp:
            if not json.load(resp).get("smtp_host"):
                sys.exit("Supabase chưa bật SMTP riêng nên chưa nhận mẫu mail.\n"
                         "Vào Authentication → Emails → SMTP Settings, điền Gmail SMTP, lưu, rồi chạy lại.")

    if with_smtp:
        status = resend_domain_status(resend_key)
        if status != "verified":
            sys.exit(f"Tên miền gửi thư trên Resend chưa xác minh (trạng thái: {status}).\n"
                     "Bật SMTP lúc này sẽ làm mail đăng ký bị lỗi. Thêm bản ghi DNS rồi chạy lại,\n"
                     "hoặc chạy 'templates' để chỉ đẩy mẫu mail.")

    payload = {} if not with_smtp else {
        "smtp_host": "smtp.resend.com",
        "smtp_port": "465",
        "smtp_user": "resend",
        "smtp_pass": resend_key,
        "smtp_admin_email": SENDER_EMAIL,
        "smtp_sender_name": SENDER_NAME,
    }
    for key, t in TEMPLATES.items():
        payload[f"mailer_subjects_{key}"] = t["subject"]
        payload[f"mailer_templates_{key}_content"] = render(t)

    req = urllib.request.Request(
        f"https://api.supabase.com/v1/projects/{PROJECT_REF}/config/auth",
        data=json.dumps(payload).encode("utf-8"),
        method="PATCH",
        headers={"Authorization": f"Bearer {sb_token}", "Content-Type": "application/json"},
    )
    try:
        with urllib.request.urlopen(req) as resp:
            print("Supabase đã nhận cấu hình, HTTP", resp.status)
            if with_smtp: print(f"Người gửi: {SENDER_NAME} <{SENDER_EMAIL}> qua smtp.resend.com:465")
    except urllib.error.HTTPError as e:
        sys.exit(f"Supabase từ chối (HTTP {e.code}): {e.read().decode('utf-8', 'replace')[:500]}")


if __name__ == "__main__":
    cmd = sys.argv[1] if len(sys.argv) > 1 else "build"
    if cmd == "build":
        build()
    elif cmd == "apply":
        apply(with_smtp=True)
    elif cmd == "templates":
        apply(with_smtp=False)
    else:
        sys.exit("Dùng: build | templates | apply")
