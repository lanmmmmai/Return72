# Hỏi Saly — hướng dẫn dựng máy chủ (DeepSeek + Supabase)

Người chơi bấm **Hỏi Saly** trên HUD (hoặc phím **H**) và hỏi về Thành cổ Quảng Trị hay về trò chơi. Saly trả lời bằng DeepSeek, nhưng **chỉ dựa trên bộ tư liệu bạn đã duyệt**.

```
Game (web / iOS / Mac)  ──►  Supabase Edge Function "saly-ask"  ──►  DeepSeek API
   không chứa key bí mật       giữ key DEEPSEEK_API_KEY (secret)
                               đọc bảng saly_knowledge (tư liệu)
                               đếm lượt hỏi trong bảng saly_usage
```

Vì sao không gọi DeepSeek thẳng từ game: bản web và iOS có thể bị mở ra xem, nên key nằm trong game sẽ bị lấy mất. Key chỉ nằm trong phần Secrets của Supabase.

Máy chủ dùng chính dự án Supabase mà game đang dùng để đăng nhập, nên bạn không phải tạo thêm tài khoản hay cài Node hay Cloudflare.

---

## Bước 1 — Lấy key DeepSeek (bạn tự làm)

1. Vào https://platform.deepseek.com, đăng nhập.
2. Vào **Top up** và nạp một ít tiền. DeepSeek trả trước; vài USD là đủ cho cả đợt bảo vệ.
3. Vào **API keys → Create new API key**. Đặt tên, ví dụ `return72-saly`, rồi sao chép key (bắt đầu bằng `sk-`).
4. **Không** dán key vào game, vào chat hay vào git. Chỉ dán ở Bước 3.

## Bước 2 — Đưa máy chủ lên Supabase

Mở Terminal trong thư mục dự án (`~/Projects/RETURN72`) rồi chạy:

```bash
python3 Tools/Supabase/deploy_saly_ask.py
```

Script này dùng Supabase access token đã có sẵn ở `~/.config/supabase/token`, giống lúc làm thư chào mừng. Script sẽ:

- tạo bảng `saly_knowledge`, `saly_usage` và hàm đếm lượt `saly_take_quota`. Cả hai bảng đều khóa với người chơi, chỉ máy chủ đọc được.
- nạp các mục tư liệu từ `Tools/Supabase/saly_knowledge.json`.
- deploy hàm `saly-ask`.
- hỏi thử một câu. Vì chưa có key, câu trả lời sẽ ở chế độ `mock`, tức là trích nguyên văn tư liệu.

## Bước 3 — Dán key DeepSeek vào Supabase (bạn tự làm)

1. Vào https://supabase.com/dashboard và mở dự án RETURN 72 (`zqwqtlhuovleggoqiode`).
2. Vào **Edge Functions → Secrets** (hoặc **Project Settings → Edge Functions**).
3. Thêm secret:
   - Name: `DEEPSEEK_API_KEY`
   - Value: key `sk-...` ở Bước 1
4. Bấm **Save**. Hàm sẽ dùng key ngay ở lượt hỏi kế tiếp, không cần deploy lại.

Các secret dưới đây là tuỳ chọn, có thể thêm sau:

| Secret | Mặc định | Ý nghĩa |
|---|---|---|
| `SALY_USER_LIMIT` | 40 | Số lượt hỏi mỗi ngày cho người đã đăng nhập |
| `SALY_GUEST_LIMIT` | 15 | Số lượt hỏi mỗi ngày cho khách (tính theo IP) |
| `SALY_DAILY_TOTAL` | 2000 | Tổng lượt hỏi mỗi ngày của cả game; vượt mức này thì Saly hẹn hôm sau. Đây là hàng rào chống tốn tiền. |
| `DEEPSEEK_MODEL` | `deepseek-chat` | Đổi model nếu DeepSeek đổi tên |

## Bước 4 — Kiểm tra

```bash
python3 Tools/Supabase/deploy_saly_ask.py status
```

```bash
python3 Tools/Supabase/deploy_saly_ask.py ask "Thành cổ Quảng Trị bị đánh bao nhiêu ngày?"
```

```bash
python3 Tools/Supabase/deploy_saly_ask.py ask "Anh Tín có phải người thật không?"
```

```bash
python3 Tools/Supabase/deploy_saly_ask.py ask "Giải giúp mình bài toán lớp 10"
```

Mỗi câu trả lời có nhãn chế độ. Ý nghĩa:

- `[online]`: DeepSeek đã trả lời. Như vậy là chạy đúng.
- `[mock]`: chưa thấy key. Kiểm tra lại tên secret ở Bước 3.
- `[fallback]`: có key nhưng DeepSeek báo lỗi, thường do hết tiền hoặc key sai. Xem nhật ký ở Dashboard → Edge Functions → saly-ask → **Logs**.
- `[no_info]`: câu hỏi không khớp mục tư liệu nào. Saly trả lời "chưa có tư liệu" và không gọi DeepSeek, nên không tốn tiền.

## Bước 5 — Duyệt tư liệu (quan trọng trước khi bảo vệ)

File `Tools/Supabase/saly_knowledge.json` là nguồn duy nhất. Mỗi mục gồm:

- `kind`:
  - `lich_su`: sự kiện thật
  - `dia_danh`: địa danh
  - `tro_choi`: nội dung hư cấu của game
  - `ky_vat`: kỷ vật
  - `saly`: về chính Saly
- `text`: nội dung Saly được phép nói.
- `check`: điều bạn cần đối chiếu tư liệu, ví dụ con số 328.000 tấn bom đạn hay các năm 1809/1837.
- `approved`: `true` thì Saly được dùng; `false` thì Saly bỏ qua mục đó.

Sau khi sửa file, chạy lệnh sau. Nó cập nhật cả máy chủ và bản đóng gói trong game, dùng khi mất mạng:

```bash
python3 Tools/Supabase/deploy_saly_ask.py knowledge
```

Có thể sửa nhanh trong Supabase **Table Editor → saly_knowledge**, nhưng lần chạy `knowledge` sau sẽ ghi đè bằng nội dung file JSON. Nên sửa trong file.

## Saly được dặn những gì (luật trong hàm)

- Chỉ dùng TƯ LIỆU được gửi kèm; không thêm số liệu, tên hay ngày tháng ngoài tư liệu.
- Không đủ tư liệu thì nói câu "Saly chưa có tư liệu về điều này…".
- Nhân vật trong game (Hải, Tín, Toàn, Nghiêm, Duyên…) phải được nói rõ là hư cấu.
- Giọng trang nghiêm; không mô tả thương tích, không cổ vũ bạo lực, không công kích ai.
- Từ chối câu hỏi ngoài chủ đề (bài tập, chính trị hiện nay, viết mã…).
- Trả lời tối đa khoảng 90 chữ, tiếng Việt, không markdown.
- Máy chủ **không lưu câu hỏi** của người chơi, chỉ đếm số lượt theo ngày. Số đếm cũ hơn 30 ngày được xóa.

## Trong game

- Mở bằng nút **Hỏi Saly** trên dải nút góc trên phải, nút mờ ở Hồi 4, hoặc phím **H**. Game tạm dừng khi khung đang mở.
- Có 4 câu hỏi gợi ý, đổi theo hồi đang chơi.
- Cách gõ theo từng bản:
  - Bản web: ô nhập HTML, gõ được tiếng Việt bằng Telex/VNI và bàn phím điện thoại.
  - iOS: bàn phím hệ thống.
  - Mac: ô chữ trong game.
- Khi mất mạng hoặc máy chủ lỗi, Saly trả lời bằng tư liệu đóng gói sẵn, có nhãn "ngoại tuyến".
- Phải build lại web/iOS thì người chơi mới có tính năng này.

## Chạy thử trên máy, không cần Supabase

```bash
python3 Tools/Supabase/saly_local_server.py
```

Sau đó chạy game với tham số `-r72salyurl http://127.0.0.1:8799/saly-ask`. Máy chủ giả lập dùng đúng code tìm tư liệu của hàm thật, chỉ khác là không gọi DeepSeek.

## Chi phí

Mỗi lượt hỏi gửi khoảng 1.500–2.500 token (luật cộng 5 mục tư liệu) và nhận về khoảng 200 token. Với giá DeepSeek hiện tại, 1.000 lượt hỏi thường chỉ tốn cỡ vài chục cent, nhưng hãy xem bảng giá mới nhất ở platform.deepseek.com. `SALY_DAILY_TOTAL` chặn chi phí theo ngày.

## Tắt tạm thời

Xóa secret `DEEPSEEK_API_KEY`: Saly quay về chế độ `mock`, trích tư liệu và không tốn tiền. Hoặc đặt `SALY_DAILY_TOTAL` = 1.
