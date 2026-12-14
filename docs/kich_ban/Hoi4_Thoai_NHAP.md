# Hồi 04 · Hiện tại · Cửa Tây — BẢN NHÁP THOẠI

> **Trạng thái: NHÁP do Claude viết, chờ tác giả duyệt.** Chưa đưa vào game.
> Viết theo checklist RETURN72_Checklist_theo_man_v2 (sheet Hoi4, H4-01 → H4-10), nối tiếp Hồi 01–03 đã có trong game.
> Hiện tại, Cửa Tây. Thời lượng mục tiêu 4–5 phút. Ý thức trở về · MP-05.

## Quy ước

- Hồi 04 **không có nhiệm vụ** (H4-02, đã có): đi tự do, chỉ nút "Kỷ vật" nhỏ mờ (đã có). Ba đoạn ECHO **không bắt buộc**: người chơi có thể đi thẳng tới MP-05 mà không nghe đoạn nào.
- Mỗi đoạn ECHO là **một giọng, một hai câu**, nói như kể lại sau nhiều năm. Không hô hào, không kết luận thay người chơi.
- Ba đoạn đổi theo ba cờ `binary_choice_1/2/3_branchB` → đủ 8 tổ hợp (H4-09).
- Câu trong ECHO Hồi 04 **không lặp lại** câu đã dùng ở MP-01 ECHO (Hồi 01) và MP-03 ECHO (Hồi 02) — checklist H4-05 ghi "câu nhánh A trùng MP-03, cần bớt".
- **[CHƯA CHỐT]:** H4-03 thân thể sinh viên quay lại cuối Hồi 04 (Lock 10), H4-07 HUD ẩn hoàn toàn hay có thể ẩn.

---

## Cửa Tây hiện tại (H4-01 — đã có phần lớn)

*Cùng vị trí Hải ở lại năm 1972. Nắng, gió, chim. Không hỏa lực, không nhạc (đã có: trang kết lặng nhạc). Bồn hoa, tường gạch rêu.*
**Không lời mở đầu.** Người chơi tự đi.

Ba chỗ dừng, mỗi chỗ có một vòng ký ức rất mờ (không trụ sáng, không chữ nổi) — khi đứng yên trong vòng 2 giây thì đoạn ECHO phát:
1. **Bậc gạch dưới vòm cổng** → Đoạn 1
2. **Lỗ châu mai trên tường** → Đoạn 2
3. **Mép bờ hào nhìn về phía sông** → Đoạn 3

## Đoạn 1 · theo Lựa chọn 01 — giọng Bộ đội 1 (H4-04)

- **Nhánh A (kéo người trước):** "Sau này về quê, mỗi lần mưa to tôi lại nhớ đôi tay run run dỡ gạch."
- **Nhánh B (nối dây trước):** "Tôi không giận nữa. Sợi dây hôm ấy giữ cho cả tuyến còn nghe được nhau."

## Đoạn 2 · theo Lựa chọn 02 — giọng Tín hoặc im lặng (H4-05)

- **Nhánh A (thuốc cho Tín) — giọng Tín:** "Tôi sống đến lúc tóc bạc. Cái bi đông móp, tôi vẫn còn giữ."
  *(khác câu MP-03 "Thuốc đắng lắm…", không nhắc lại chuyện thuốc)*
- **Nhánh B (đạn cho chốt) — im lặng:** không lời. Chỉ tiếng gió qua lỗ châu mai, một tiếng chim, và một tiếng kim loại rất khẽ như nắp bi đông chạm gạch.

## Đoạn 3 · theo Lựa chọn 03 — giọng Toàn (H4-06)

- **Nhánh A (tổ liên lạc qua trước):** "Sang bờ, tôi đọc đủ tên. Có những tên tôi đọc hai lần, cho chắc."
- **Nhánh B (thương binh qua trước):** "Cuốn sổ ướt mất mấy trang. Những cái tên ấy, tôi học thuộc từ đêm đó."

## Kết · MP-05, dòng chữ "Hết" (H4-08)

*Chạm MP-05 → trang kết (đã có: màn đen, chữ "Hết", rồi bảng tổng kết ba lựa chọn + kỷ vật).*
Checklist: "câu kết cần bớt giải thích". Bản nháp đề xuất **hai cách, tác giả chọn một**:
- **Cách 1 (tối giản):** không thêm câu nào. Màn đen → "Hết".
- **Cách 2:** một dòng duy nhất trước "Hết", không lời đọc: *"Thành cổ Quảng Trị · 28/6 – 16/9/1972"*.

Đề xuất bỏ câu thơ đang có trên bảng tổng kết ("Đò xuôi Thạch Hãn xin chèo nhẹ…") **hoặc** chuyển thành chú thích nguồn nhỏ, vì checklist yêu cầu bớt giải thích. [KIỂM CHỨNG] tác giả và quyền trích câu thơ nếu giữ.

## Thân thể sinh viên ở cuối Hồi 04 (H4-03 — CHƯA CHỐT, Lock 10)

Không viết thoại. Hai phương án để tác giả chọn:
- **Giữ góc nhìn ý thức** đến hết (như Hồi 00): không thấy thân thể, không lời.
- **Thân thể quay lại**: sau "Hết", một khung hình người sinh viên đứng ở Cửa Tây giữa đoàn, không thoại, rồi tắt.

---

## Ghi chú triển khai (cho Claude khi được duyệt)

| Mục | Việc trong code |
|---|---|
| H4-01 | Ba vòng ký ức mờ ở Cửa Tây hiện tại (Hồi 04), phát khi đứng yên 2 giây |
| H4-04/05/06 | Ba đoạn ECHO theo cờ, phụ đề + (sau này) giọng; nhánh im lặng dùng âm nền |
| H4-08 | Theo cách tác giả chọn: không câu, hoặc một dòng mốc trước "Hết"; xử lý câu thơ trên bảng tổng kết |
| H4-09 | Mở rộng kiểm thử 8 tổ hợp: mỗi tổ hợp ra đúng ba đoạn, không trùng câu MP-01/MP-03 |
| H4-03, H4-07 | Chưa làm — chờ chốt |

Trước khi đưa vào game cần tác giả: (1) duyệt hoặc sửa lời; (2) chọn Cách 1 hay Cách 2 cho câu kết; (3) giữ, bỏ hay chuyển câu thơ trên bảng tổng kết.
