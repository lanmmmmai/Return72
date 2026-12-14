# RETURN72 — Đối chiếu Thành cổ Quảng Trị hiện tại với scene Unity

Ngày kiểm tra: 2026-11-20. Scene: `GB_Walls_Prototype` (bố cục tour của `CitadelModelPlacer`).

## 1. Thực tế hiện nay (theo nguồn)

| Hạng mục | Mô tả | Nguồn |
| :--- | :--- | :--- |
| Mặt bằng | Thành vuông, chu vi ~2.160 m, diện tích ~18,5 ha | Wikipedia, VnExpress |
| Tường | Gạch, cao ~4 m, nhiều đoạn còn loang lổ vết đạn | Wikipedia, VnExpress |
| Cổng | 4 cổng giữa 4 mặt, vòm rộng 3,4 m, trên có vọng lâu mái ngói. Cổng chính (Tiền) hướng Nam, cổng Hậu hướng Bắc | Wikipedia, VnExpress |
| Pháo đài góc | Mỗi góc thành có một pháo đài nhô ra | Wikipedia |
| Hào nước | Bao quanh thành, rộng ~18 m, sâu ~3 m | VnExpress |
| Đài tưởng niệm | Ở trung tâm. Mặt bằng bát giác, 4 lối lên theo 4 hướng, 81 bậc, đỉnh có chỗ dâng hương; cây đèn đỏ cao 8,1 m (81 ngày đêm) | mia.vn, junglebosstours |
| Bảo tàng | Trong thành; một nguồn ghi ở góc Tây Nam | vietnamnet (EN) |
| Công trình khác | Tháp chuông, nhà hành lễ; bến thả hoa trên sông Thạch Hãn (ngoài thành) | mia.vn |

## 2. Đối chiếu với scene

| Hạng mục | Trước | Sau lần bổ sung này |
| :--- | :--- | :--- |
| Cổng Tiền (Nam) + 2 cánh tường | Có (`thanhco.glb`, `congthanh.glb`) | Giữ nguyên |
| Tường thành khép kín 4 mặt | **Thiếu** (chỉ ~38 m quanh cổng Nam) | **Đã thêm** (`CitadelCompletionBuilder`), có tường nữ 2 bên và mặt lát đỉnh |
| Cổng Tả (Đông), Hữu (Tây), Hậu (Bắc) | **Thiếu** | **Đã thêm**, dùng lại `thanhco.glb` (cùng kiểu cổng Tiền) |
| 4 pháo đài góc | **Thiếu** | **Đã thêm**, dạng giản lược (khối vuông + bệ xoay 45°) |
| Hào phía Nam + cầu | Có | Giữ nguyên, nối thêm 2 đầu hào ra tới góc |
| Hào phía Đông, Tây, Bắc | **Thiếu** | **Đã thêm**, kè đá 2 bờ, tường chắn vô hình bờ trong |
| Cầu qua hào ở 3 cổng còn lại | **Thiếu** | **Đã thêm**, mặt cầu thấp 0,25 m + lan can |
| Lối đi từ 4 cổng vào Đài tưởng niệm | Chỉ trục Nam | **Đã thêm** 3 trục Đông, Tây, Bắc |
| Đài tưởng niệm trung tâm | Có (`daituongniem.glb`) | Cần bạn kiểm tra trong Blender: bát giác, 4 lối lên, cây đèn đỏ 8,1 m |
| Bảo tàng | Có, đặt ở phía Đông (x = +27,5) | **Chưa đổi.** Một nguồn ghi góc Tây Nam; nguồn chưa đủ chắc để dời |
| Tháp chuông, nhà hành lễ | **Thiếu** | **Chưa dựng**: chưa có vị trí đáng tin |
| Vết đạn trên tường | Một phần (model) | Tường mới có texture loang lổ nhẹ |
| Hố bom trong thành | **Thiếu** | Chưa dựng (thuộc cảnh 1972, nên làm theo từng Hồi) |

## 3. Tỷ lệ và giả định

- Scene dùng **tỷ lệ thu gọn** của bố cục tour: cổng Nam ở gốc, Đài tưởng niệm ở z = 52, nên thành là hình vuông cạnh **104 m** (thực tế ~540 m). Đổi `halfSize` trong `CitadelCompletionBuilder` nếu muốn mở rộng.
- Tường mới cao 6,1 m, dày 3,4 m để khớp với `congthanh.glb` đang dùng, không theo số 4 m của nguồn.
- Hào Đông/Tây/Bắc đặt ngang mặt đất (nền đất là một khối liền), còn hào Nam nằm thấp hơn. Muốn hào trũng như thật cần chia lại nền đất trong `EnsureGroundFloor`.

## 4. Lưu ý cho mobile

- Phần mới dựng chỉ thêm 5 mesh gộp (mỗi vật liệu một mesh, vài nghìn tam giác) và BoxCollider.
- 3 cổng mới thêm ~96.000 tam giác (3 × 32.000). Cây (`cay*.glb`, 24.000 tam giác mỗi cây × ~40 cây) mới là phần nặng nhất, nên làm LOD hoặc giảm lưới trong Blender.
- **Quan trọng:** khi chạy bản build (iOS/Android), `CitadelModelPlacer` nạp `.glb` từ `Application.dataPath`, nhưng thư mục này không có file `.glb` trên điện thoại, nên model sẽ không hiện. Cần chuyển sang prefab tham chiếu trực tiếp hoặc `StreamingAssets` trước khi build mobile.

## 5. Chạy và kiểm tra trực tiếp

Menu **RETURN72 > Kiểm tra Thành cổ** (file `Assets/_RETURN72/Editor/CitadelCheckMenu.cs`):

| Mục menu | Tác dụng |
| :--- | :--- |
| Chạy kiểm tra (bỏ intro, camera bay) — `Cmd+Shift+K` | Mở `GB_Walls_Prototype`, Play, bỏ cảnh mở đầu và màn đăng nhập, bật camera bay |
| Chạy bình thường (có intro + đăng nhập) | Play như người chơi thật |
| Xem trước phần thành bổ sung (Edit mode) | Dựng tường, hào, cầu mới ngay trong Scene view, không cần Play |
| Xóa bản xem trước | Xóa object `_CitadelCompletion` vừa dựng |

Điều khiển camera kiểm tra (`CitadelInspectCamera`):

- Phím **1–8** hoặc nút trên bảng bên phải: Cổng Tiền, toàn cảnh, cổng Tây, cổng Đông, cổng Hậu, pháo đài Tây Nam, Đài tưởng niệm, chỗ nối tường mới với tường gốc.
- **Chuột phải + kéo** để xoay, **WASD** đi, **Q/E** xuống/lên, **Shift** nhanh x4, **cuộn chuột** đổi tốc độ, **H** ẩn/hiện bảng.
- Trên điện thoại: kéo nửa trái để đi, kéo nửa phải để xoay, nút ▲/▼ để lên/xuống.
- Bảng hiển thị FPS và tọa độ camera. Gửi tọa độ kèm ảnh chụp khi cần sửa chỗ nào.

Chế độ kiểm tra chỉ có trong Editor và tự tắt khi dừng Play, không ảnh hưởng bản build.

## 6. Nguồn

- [Wikipedia — Citadel of Quảng Trị](https://en.wikipedia.org/wiki/Citadel_of_Qu%E1%BA%A3ng_Tr%E1%BB%8B)
- [VnExpress — Thành cổ Quảng Trị xưa và nay](https://vnexpress.net/thanh-co-quang-tri-xua-va-nay-4938680.html)
- [mia.vn — Cẩm nang Thành cổ Quảng Trị](https://mia.vn/cam-nang-du-lich/thanh-co-quang-tri-12501)
- [Jungle Boss — Thành cổ Quảng Trị](https://junglebosstours.com/vi/kham-pha/blog-du-lich/thanh-co-quang-tri)
- [VietNamNet — Quang Tri ancient citadel](https://vietnamnet.vn/en/quang-tri-ancient-citadel-a-historical-relic-site-661028.html)
- [Nhân Dân — Phát huy giá trị Di tích quốc gia đặc biệt Thành Cổ Quảng Trị](https://nhandan.vn/phat-huy-gia-tri-di-tich-quoc-gia-dac-biet-thanh-co-quang-tri-post978263.html)
