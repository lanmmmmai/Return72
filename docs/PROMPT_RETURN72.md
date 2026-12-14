# RETURN72 — Prompt phát triển tiếp (bản đã đối chiếu với project)

Ngày lập: 2026-11-25. Prompt viết theo cấu trúc mẫu "Starry Night", nhưng cho project Unity hiện có. Mục **[Hiện trạng]** ghi những gì đã làm, để AI **làm tiếp chứ không viết lại**. Các mục còn lại là phần **còn thiếu**, đã được bổ sung.

---

## Prompt

Tiếp tục phát triển game **RETURN 72** — game phiêu lưu góc nhìn thứ ba về **81 ngày đêm bảo vệ Thành cổ Quảng Trị (28/6–16/9/1972)** — trong project Unity có sẵn. Không tạo project mới, không viết lại hệ thống đã chạy được. Đọc `docs/` trước khi sửa code.

### [Nền tảng kỹ thuật]

* Unity **6000.6.7f1**, **URP 17.6**, **New Input System** (`Assets/InputSystem_Actions.inputactions`: Move, Look, Attack, Interact, Crouch, Jump, Sprint), **glTFast 6.14.1**, **ProBuilder 6.1.4**, **Odin Inspector/Validator 4.1**.
* Nền tảng chính: **iPhone 15 Plus, màn hình ngang, 60 FPS**, bundle `com.return72.quangtri`, IL2CPP ARM64, Metal. Phụ: macOS Editor để phát triển. Build bằng menu `RETURN72 > iOS > 2. Build iPhone`, xuất ra `~/Builds/RETURN72_iOS` (ngoài iCloud).
* Model nằm ở `Assets/_RETURN72/Art/Models/*.glb`. Lúc chạy, luôn lấy đường dẫn qua `RETURN72.Return72ModelPaths`: Editor đọc thư mục gốc, máy thật đọc `StreamingAssets/RETURN72Models`, và `Return72ModelBuildCopier` tự chép file khi build. **Không** đọc `Application.dataPath` trực tiếp.
* Code theo cấu trúc trong `docs/PROJECT_STRUCTURE.md` và `docs/GAME_ARCHITECTURE.md`, namespace `RETURN72.*`, không cài thêm package nếu chưa hỏi.
* Không thêm component trùng loại trên cùng GameObject, vì Odin sẽ báo "Duplicate Components". Kiểm tra Odin khi Play và khi Build đang tắt. Không bật lại nếu chưa hỏi.

### [Hiện trạng — đã có, giữ nguyên và mở rộng]

* Scene chính `Assets/_RETURN72/Scenes/GB_Walls_Prototype.unity`. `CitadelModelPlacer` dựng bố cục tour theo **tỷ lệ thu gọn**: Cổng Tiền (Nam) ở gốc tọa độ, **Đài tưởng niệm ở tâm (0, 0, 52)**, thành vuông cạnh **104 m**. Thành có 4 cổng (`thanhco.glb`), tường (`congthanh.glb`), hào và cầu đá ở 4 mặt, bảo tàng, chòi nghỉ, bồn hoa, hàng dừa và cây, xe khách và đoàn sinh viên đi bộ.
* `CitadelCompletionBuilder` dựng 4 pháo đài góc, hào 3 mặt và lối đi vào Đài tưởng niệm (low-poly, gộp mesh, chép vật liệu gốc).
* Mở đầu: xe khách tới, logo chữ đá rơi, màn **Đăng nhập/Đăng ký** (Supabase, cache JSON offline, deep link `return72://`). Sau đó là `MemorialChamberSequence`: hầm vòm "Hành trang người lính", chạm hộp kính để **xuyên về 1972**.
* `PlayerController` (CharacterController: đi 2 m/s, chạy 5 m/s, nhảy 1,2 m), `MobileTouchJoystick`, `MobileCombatSkillHUD` (joystick, nút kỹ năng, safe area iPhone), `Return72MobileGraphics` (60 FPS, vật liệu trong Resources để không bị strip shader).
* Chế độ kiểm tra `RETURN72 > Kiểm tra Thành cổ` (Cmd+Shift+K): bỏ intro, bật camera bay có 8 điểm nhìn, hiện FPS.

### [Phong cách hình ảnh]

* Bán thực tế, tôn nghiêm, không hoạt hình. Hai thời kỳ dùng chung một bố cục:
  * **Hiện tại (2020s):** trời miền Trung âm u sáng dịu, tường gạch rêu loang lổ vết đạn, cỏ xanh, hồ sen ở hào, công viên tưởng niệm.
  * **1972:** cùng vị trí nhưng tường đổ nát, mái cổng sập một phần, **hố bom** dày đặc, khói, bụi, ánh lửa cam đỏ, trời xám chì, mưa mùa hè, xác cây cháy. Chỉ có lửa và pháo sáng là có màu ấm, còn lại lạnh và bạc màu.
* Chuyển cảnh giữa hai thời kỳ (lóe sáng, rung, âm thanh dội lại) phải mượt và dùng lại được.
* Tôn trọng lịch sử: **không máu me, không tôn vinh bạo lực, không biếm họa** người lính phía bên kia. Hải hy sinh **ngoài màn hình** tại Cửa Tây. Công trình tái dựng phải gắn nhãn **RECONSTRUCTION** trong game.

### [Thế giới — bổ sung phần còn thiếu]

* **Phiên bản 1972 của Thành cổ** (chưa có): tường và cổng đổ nát, hố bom, công sự, chiến hào, hầm trú ẩn (`hamtruam.glb`), bao cát (`baocat.glb`), cọc gỗ (`cocgo.glb`), xe tăng hỏng (`xetang.glb`), thùng phuy (`thungphuy.glb`). Bật/tắt theo `TimelineState`.
* **5 Điểm Ký Ức** (chưa có), mỗi điểm là một vùng kích hoạt có hiệu ứng nhận biết:
  * MP-01 Cửa Đông (Gateway, mở Hồi 1)
  * MP-02 Hầm Dinh tỉnh trưởng (Gateway, mở Hồi 2, RECONSTRUCTION, phía ngoài cổng Tây gần sông)
  * MP-03 Bến Vượt (Echo, trở về hiện tại sau 60–90 giây)
  * MP-04 Góc Đông Bắc (Gateway, mở Hồi 3)
  * MP-05 Cửa Tây (Closure)
* **Sông Thạch Hãn và Bến Vượt** phía Tây (chưa có): mặt nước, bờ cát, thuyền (`thuyen.glb`), mái chèo (`cheo.glb`), bến thả hoa.
* **Tháp chuông và nhà hành lễ** (chưa có, cần tra vị trí thật trước khi đặt).
* **Đài tưởng niệm**: kiểm tra mặt bằng bát giác, 4 lối lên, 81 bậc, cây đèn đỏ cao 8,1 m. Sửa model nếu sai.
* Cỏ và chi tiết nhỏ chỉ sinh quanh người chơi. Cây xa dùng **LOD hoặc billboard**: mỗi cây hiện ~24.000 tam giác × ~40 cây là quá nặng cho iPhone.

### [Nhân vật & Điều khiển — bổ sung phần còn thiếu]

* **Hải**: 20 tuổi, quê Quảng Trị, sinh viên Lịch sử, trinh sát năm 1972. Bản hiện tại mặc áo sinh viên; bản 1972 mặc quân phục, mũ cối, ba lô (`balo.glb`), bi đông. Hiện tại Hải chỉ là capsule, cần **model có khung xương + Animator** (Idle, Walk, Run, Jump, Crouch, Carry, Interact). Hệ thống "đi bộ bằng biến dạng đỉnh" của đoàn sinh viên chỉ dùng tạm cho NPC.
* **Camera góc ba tự viết** `ThirdPersonCamera` (chưa có): xoay theo kéo màn hình hoặc chuột, chụm 2 ngón để zoom, SphereCast chống xuyên tường, tự đi theo khi người chơi không chạm.
* **Máy tính**: WASD, Shift chạy, Space nhảy, C cúi, E tương tác, chuột phải xoay camera, cuộn để zoom.
* **Điện thoại**: joystick dưới trái, nút Nhảy/Tương tác/Cúi dưới phải, kéo nửa phải để xoay camera, chụm để zoom. Nút đủ lớn, nằm trong safe area.
* **Stamina ("sức người")**: tốn khi chạy và vác đồng đội, hồi khi đứng. **Sức mang**: tối đa 1 vũ khí chính + vài băng đạn/lựu đạn.
* **Chiến đấu**: theo `docs/GAMEPLAY_SYSTEMS.md` là trinh sát và sinh tồn. `MobileCombatSkillHUD` hiện theo kiểu MOBA (thanh máu có cấp độ, số sát thương bay lên), lệch tông tôn nghiêm. Giữ bố cục nút, bỏ số sát thương và cấp độ, thay bằng phản hồi trầm hơn: rung, âm thanh, chớp đỏ mép màn hình.

### [Hệ thống gameplay — chưa có, cần làm]

* `Interactable` (≤ 2,5 m, kiểm tra hướng nhìn bằng dot product, gợi ý `[E] Tương tác` hoặc nút trên mobile).
* `DialogueGraph` (ScriptableObject: lời thoại, lựa chọn, điều kiện theo cờ, hành động) và khung hội thoại có phụ đề.
* `MissionSO` với các loại mục tiêu Story Beat / Cutscene / Choice / Reach / Interact / Collect, kèm dòng nhiệm vụ trên HUD.
* `EventBus` để các hệ thống không gọi thẳng nhau.
* `SaveService`: JSON tại `persistentDataPath/return72_save.json`, có `SaveVersion`. Lưu vị trí Hải, cờ, nhiệm vụ, vật phẩm (gồm **bi đông móp A3**), trạng thái hội thoại. Đồng bộ với bảng tiến độ Supabase đã có.
* **3 lựa chọn nhị phân** (8 tổ hợp), không có điểm đạo đức, không đổi kết cục lịch sử.
* **Cutscene bằng Unity Timeline** cho chuyển cảnh 1972 ↔ hiện tại và các mốc Hồi 1–4.
* **HUD Hồi 4**: ẩn thanh trạng thái và icon nhiệm vụ, chỉ giữ gợi ý tương tác tối giản.

### [Âm thanh — chưa có]

* Nền hiện tại: gió, chim, côn trùng, nước hào. Nền 1972: pháo xa, máy bay (`maybaydich.glb`), mưa, lửa.
* Bước chân theo mặt đất (gạch, cỏ, bùn), âm thanh chuyển thời kỳ, nhạc nền nhẹ. Có thanh âm lượng riêng cho nhạc, hiệu ứng và lời thoại.

### [Giao diện & Tiện ích — chưa có]

* Menu tạm dừng (Tiếp tục / Cài đặt / Thoát), cài đặt chất lượng đồ họa, độ nhạy camera, âm lượng, phụ đề.
* Màn hình tải khi chuyển scene hoặc thời kỳ, chữ tiếng Việt hiển thị đủ dấu.
* Bảng "Kỷ vật" xem lại các vật phẩm lịch sử đã nhặt, kèm đoạn mô tả và nguồn.

### [Hiệu năng mobile — bổ sung]

* Tự hạ độ phân giải render và chất lượng bóng khi FPS < 50 kéo dài, tự tăng lại khi ổn.
* Phần dữ liệu game trong bản build iOS (`Data/`) hiện **~1,4 GB**: giảm texture model (mỗi model đang 3 ảnh 2048×2048 cho màu, normal, metallic-roughness) xuống 1024 hoặc nén ASTC. Gộp mesh tĩnh, bật GPU instancing cho cây.
* Va chạm dùng BoxCollider đơn giản, không dùng MeshCollider cho mesh > 20.000 tam giác.
* Mục tiêu: **60 FPS ổn định trên iPhone 15 Plus**, tải scene < 15 giây, bộ nhớ < 1,5 GB.

### [Tài liệu]

* Cập nhật `docs/DEVELOPMENT_ROADMAP.md`: Phase 10 hiện ghi "build PC macOS", phải đổi thành **iOS (iPhone 15 Plus)**, và đánh dấu các phase đã xong.
* Mỗi hệ thống mới có một mục trong `docs/GAMEPLAY_SYSTEMS.md` ghi trạng thái (chưa làm / đang làm / xong).

### [Kiểm tra sau khi làm]

Sau khi hoàn thành, hãy:

1. Biên dịch (không có lỗi CS) và chạy `RETURN72 > Kiểm tra Thành cổ > Chạy kiểm tra`. Chụp ảnh từ các điểm nhìn 1–8 và ghi FPS.
2. Chạy bình thường: intro → đăng nhập → hầm vòm → chạm hộp kính → 1972. Chụp ảnh từng bước.
3. Chạy một vòng nhiệm vụ mẫu: nhặt bi đông A3, hội thoại 2 nhánh, lưu, thoát, mở lại và kiểm tra đúng vị trí, cờ, vật phẩm.
4. Build iOS và cài lên iPhone 15 Plus. Ghi FPS, thời gian tải và dung lượng app.
5. Báo lại **phần nào đã kiểm tra thật** (có ảnh hoặc log) và **phần nào chưa kiểm tra được**, kèm lý do. Không ghi "đã xong" cho phần chưa chạy thử.

---

## Phụ lục — Kết quả đối chiếu project (2026-11-25)

| Hạng mục theo thiết kế | Trạng thái trong project |
| :--- | :--- |
| Môi trường Thành cổ (hiện tại) | Có, tỷ lệ thu gọn 104 m |
| Thành cổ 1972 (đổ nát, hố bom) | **Thiếu** |
| PlayerController + joystick | Có |
| Model Hải + Animator | **Thiếu** (Hải là capsule, không có file `.controller`/`.anim`) |
| ThirdPersonCamera chống xuyên tường | **Thiếu** |
| Interactable / Dialogue / Mission / EventBus / SaveService | **Thiếu** (không có class nào) |
| Cutscene Timeline, chuyển 1972 ↔ hiện tại | Một phần (chỉ có lóe sáng ở hầm vòm, chưa có Timeline) |
| 5 Điểm Ký Ức, Hồi 1–4 | **Thiếu** |
| Stamina, sức mang | **Thiếu** |
| Chiến đấu | Có HUD kiểu MOBA, **lệch tông** so với thiết kế |
| Đăng nhập Supabase + deep link | Có |
| Âm thanh | **Thiếu** (chỉ có tiếng động cơ xe khách tạo bằng code) |
| Menu tạm dừng, cài đặt, phụ đề | **Thiếu** |
| Build iOS | Có, build thành công; dữ liệu game ~1,4 GB (chưa đo dung lượng app thật trên iPhone) |
| LOD / giảm texture cho mobile | **Thiếu** |
| Roadmap đúng nền tảng iOS | **Lỗi thời** (vẫn ghi build PC) |
