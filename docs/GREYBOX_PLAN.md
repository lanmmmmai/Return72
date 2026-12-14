# RETURN72 — Kế hoạch dựng greybox Thành cổ (Phase 4)

Trạng thái: **Đề xuất, chờ duyệt.** Chưa cài ProBuilder, chưa tạo scene, chưa tạo mesh.

Căn cứ: [DEVELOPMENT_ROADMAP.md](DEVELOPMENT_ROADMAP.md) (Phase 4), [PROJECT_STRUCTURE.md](PROJECT_STRUCTURE.md) (scene `RT_ThanhCo_Prototype`).

---

## 1. Mục tiêu nghiệm thu Phase 4

Theo roadmap: scene prototype dựng **cổng thành, một khoảng sân nhỏ và các lối đi cơ bản bằng greybox URP**. Hải phải đi qua cổng, vào sân, và lên được lối đi trên tường bằng cầu thang.

---

## 2. Dữ liệu tham chiếu và mâu thuẫn cần biết

Nguồn đã đọc: [Wikipedia (EN) — Citadel of Quảng Trị](https://en.wikipedia.org/wiki/Citadel_of_Qu%E1%BA%A3ng_Tr%E1%BB%8B) và [VnExpress — Thành cổ Quảng Trị xưa và nay](https://vnexpress.net/thanh-co-quang-tri-xua-va-nay-4938680.html). Bài báo Lao Động về vết đạn không đọc được nội dung (trang rỗng), nên **chưa có ảnh nào được xem trực tiếp**.

| Hạng mục | Wikipedia | VnExpress | Ghi chú cho greybox |
| :--- | :--- | :--- | :--- |
| Hình dạng | Vuông | Vuông, "mỗi cạnh 500 m" | Hai nguồn đều nói vuông |
| Chu vi | 2.160 m | Không nêu | **Mâu thuẫn:** 4 × 500 m = 2.000 m, không khớp 2.160 m. Dùng số của Wikipedia làm chuẩn tạm |
| Diện tích | 18,56 ha | 18,5 ha | Khớp |
| Chiều cao tường | ~4 m | Không nêu | Dùng 4 m |
| Bề dày tường | 13,5 m ở chân; ~0,7 m ở mặt đỉnh | Không nêu | Chân dày quá lớn cho đi lại, xem mục 3 |
| Hào nước | Bao quanh, không nêu kích thước | Rộng 18 m, sâu 3 m | Dùng 18 m × 3 m |
| Cổng | 4 cổng, giữa mỗi cạnh, vòm rộng 3,4 m, có chòi mái ngói | 4 cổng; cổng chính hướng Nam; cổng Hậu phía Bắc | Chiều cao cổng và kích thước Đông/Tây **chưa có** |
| Cổng sống sót 1972 | Không nêu | Cổng Tiền và cổng Hậu chưa sập | Dùng làm tham chiếu tình trạng hậu chiến |
| Dinh tỉnh trưởng | Không nêu | Trước cửa thành phía Tây, giáp sông Thạch Hãn; sau thành sở chỉ huy và trạm cứu thương; nay là quảng trường Giải phóng | Vị trí chính xác và khoảng cách **chưa có** |
| Công trình trong thành | Không liệt kê | Hầu hết bị san bằng, không liệt kê | **Chưa có** |

**Kết luận:** đủ dữ liệu cho cổng Nam, bề dày-chiều cao tường, hào và tổng quy mô. **Thiếu** kích thước cổng Đông/Tây, vị trí Dinh tỉnh trưởng, bố cục công trình bên trong. Những phần thiếu sẽ dùng giả định ghi rõ ở mục 3.

**Về ảnh:** các ảnh tham chiếu đã biết (chỉ có chú thích, chưa xem nội dung):
- Bản đồ bố cục năm 1889: https://en.wikipedia.org/wiki/File:Layout_ancient_citadel_of_Quang_Tri_1889.jpg
- Cổng chính phía Nam: https://en.wikipedia.org/wiki/File:Thành_cổ_Quảng_Trị_4.jpg
- Đoạn tường cũ: https://en.wikipedia.org/wiki/File:Thành_cổ_Quảng_Trị_2.jpg
- Ảnh VnExpress (2025): đoạn tường "loang lổ vết đạn", bên trong thành "loang lổ hố bom", Dinh tỉnh trưởng trước cửa Tây.

Bạn nên gửi một số ảnh chụp thật (đặc biệt cổng Nam, cổng Tây, tường) để chỉnh tỷ lệ. Tôi chưa xác nhận được hình dạng cổng từ ảnh, chỉ dựa trên chú thích.

---

## 3. Thông số greybox đề xuất

Quy ước: **1 đơn vị Unity = 1 m**. Hải cao 1,8 m (theo `CharacterController` đã làm ở Phase 2).

**Giả định cho prototype (không phải số liệu lịch sử):** chỉ dựng một phân đoạn nhỏ quanh cổng Nam, không dựng cả thành 2.000 m.

| Thành phần | Số liệu | Căn cứ |
| :--- | :--- | :--- |
| Đoạn tường Nam | Dài 40 m, cao 4 m, dày **6 m** ở chân | Cao 4 m theo Wikipedia. Dày 6 m (thay vì 13,5 m) để sân và lối đi có không gian chơi. **Đã đổi so với nguồn** |
| Đỉnh tường (lối đi) | Rộng 2,5 m, lát mặt phẳng | Giả định, chưa có số liệu |
| Cổng Nam | Mở rộng 3,4 m, cao 3,0 m, vòm, chòi trên cổng cao 1,5 m | Rộng 3,4 m theo Wikipedia. Cao là giả định |
| Hào trước cổng Nam | Rộng 18 m, sâu 3 m, chỉ dựng đoạn 30 m trước cổng | Theo VnExpress. Chỉ dựng đoạn cần thiết |
| Cầu qua hào | Rộng 3,4 m (bằng cổng), dài 18 m | Suy ra từ hào và cổng |
| Sân trong | 30 m × 25 m, phẳng | Giả định, đủ cho một khoảng sân nhỏ |
| Cầu thang lên tường | Bậc cao 0,18 m, sâu 0,3 m, 22 bậc (~4 m) | Phù hợp `stepOffset` 0,3 m ở Phase 2 |
| Cổng Đông/Tây | **Chưa dựng** | Thiếu số liệu |
| Dinh tỉnh trưởng | **Chưa dựng**, chỉ placeholder hộp trống đánh dấu `RECONSTRUCTION` | Thiếu vị trí; theo quyết định đã chốt |
| Đài tưởng niệm | **Chưa dựng** | Không thuộc phạm vi prototype |

---

## 4. Cấu trúc scene và đặt tên

- Scene: `Assets/_RETURN72/Scenes/RT_ThanhCo_Prototype.unity`
- Mesh ProBuilder: `Assets/_RETURN72/World/Environment/` (ví dụ `PB_Wall_Nam`, `PB_Gate_Nam`, `PB_Moat_Nam`, `PB_Courtyard`)
- Prefab khu vực: `PF_Area_CuaNam` (chứa các mesh con tĩnh, theo quy ước trong `GAME_ARCHITECTURE.md`)
- Vật liệu greybox: 3 màu trung tính (tường, đường đi, nước/hào) để dễ nhận biết khi kiểm tra
- Hải dùng scene riêng `RT_Test_Movement` từ Phase 2; scene prototype sẽ kế thừa cách đặt Hải

---

## 5. Các bước thực hiện

**Bước 0 — Cài đặt (cần bạn duyệt):** cài package `com.unity.probuilder` qua Package Manager. Đây là **package mới**, trái nguyên tắc "không cài thêm" trong `GAME_ARCHITECTURE.md`, nên chỉ làm khi bạn đồng ý.

**Bước 1 — Mặt đất và tỷ lệ:** đặt mặt đất phẳng 120 m × 100 m. Đặt Hải để kiểm tra tỷ lệ.

**Bước 2 — Tường Nam và cổng:** dùng công cụ Shape (Wall/Arch) dựng đoạn tường 40 m × 4 m × 6 m. Dùng Poly Extrude/Delete để mở vòm cổng 3,4 m × 3,0 m ở giữa. Dựng chòi 1,5 m trên cổng.

**Bước 3 — Hào và cầu:** dựng hố hào 30 m × 18 m × 3 m dưới mặt đất trước cổng. Dựng cầu rộng 3,4 m, dài 18 m, nối qua hào.

**Bước 4 — Sân trong:** san mặt sân 30 m × 25 m, phẳng, cách mặt đất ngoài cùng bằng một bậc.

**Bước 5 — Lối đi trên tường:** dựng cầu thang 22 bậc bằng công cụ Stair, dẫn lên đỉnh tường. Mặt đỉnh tường rộng 2,5 m.

**Bước 6 — Placeholder:** đặt hộp trống cho Dinh tỉnh trưởng ngoài cổng Tây (tên `PH_DinhTinhTruong_RECONSTRUCTION`), không dựng hình chi tiết.

**Bước 7 — Va chạm và kiểm tra:** đảm bảo mesh ProBuilder có collider. Đưa Hải vào và kiểm tra: đi qua cổng 3,4 m, lên 22 bậc, đi trên đỉnh tường, không xuyên tường/hào.

**Bước 8 — Lưu:** lưu scene `RT_ThanhCo_Prototype` và prefab `PF_Area_CuaNam`.

---

## 6. Kiểm tra nghiệm thu

- [ ] Hải đi qua cổng Nam không bị vướng (cổng cao 3,0 m ≥ Hải 1,8 m).
- [ ] Hải vào được sân trong, đi quanh sân không bị kẹt.
- [ ] Hải lên được cầu thang 22 bậc (bậc 0,18 m < `stepOffset` 0,3 m).
- [ ] Hải đi trên đỉnh tường và không rơi.
- [ ] Hải không đi xuyên tường hay hào; qua cầu được.
- [ ] Hộp Dinh tỉnh trưởng được đánh dấu rõ là placeholder.

---

## 7. Quyết định cần bạn xác nhận

1. **Cài ProBuilder** (package mới, trái nguyên tắc hiện tại): đồng ý hay không?
2. **Phạm vi prototype:** chỉ đoạn cổng Nam 40 m (đề xuất), hay mở rộng thêm cổng Tây gần Dinh tỉnh trưởng?
3. **Bề dày tường:** dùng 6 m (đề xuất, đã đổi so với 13,5 m) hay giữ 13,5 m đúng nguồn?
4. **Số liệu thiếu:** bạn có tư liệu về cổng Đông/Tây, chiều cao cổng, vị trí Dinh tỉnh trưởng không? Nếu có, tôi cập nhật lại.
5. **Ảnh tham chiếu:** bạn gửi ảnh chụp cổng Nam và tường để tôi đối chiếu tỷ lệ.
