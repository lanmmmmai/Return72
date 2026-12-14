# RETURN72 — Lộ trình phát triển

Cập nhật: **2026-11-25**. Nền tảng đích chính thức: **iOS — iPhone 15 Plus** (`com.return72.quangtri`, màn hình ngang, 60 FPS, IL2CPP ARM64, Metal); nền tảng phát triển phụ: macOS Editor (Apple M2).

---

## 1. Mười giai đoạn phát triển & Trạng thái hiện tại

| Giai đoạn | Tên nội dung | Trạng thái | Kết quả kiểm tra (Verification Criteria) |
| :---: | :--- | :---: | :--- |
| **1** | **Nền tảng project & Tài liệu kiến trúc** | **Đã xong** | Bốn tài liệu `GAME_ARCHITECTURE.md`, `PROJECT_STRUCTURE.md`, `GAMEPLAY_SYSTEMS.md`, `DEVELOPMENT_ROADMAP.md` đã thiết lập và đối chiếu thực tế. |
| **2** | **Third-person Character Controller** | **Đã xong** | `PlayerController` (`CharacterController`: đi `2 m/s`, chạy `5 m/s`, nhảy `1,2 m`, cúi `1,25 m/s`, vác đồng đội `1,45 m/s`), joystick cảm ứng và thể lực "Sức người" / "Sức mang". |
| **3** | **Camera và Animation** | **Đã xong** | `ThirdPersonCamera` tự viết (chuột phải / kéo nửa phải màn hình, chụm 2 ngón zoom, `SphereCast` chống xuyên tường); model `hai_2020.glb` & `hai_1972.glb` 35 xương kèm `Animator` 7 trạng thái (`Idle`, `Walk`, `Run`, `Jump`, `Crouch`, `Carry`, `Interact`). |
| **4** | **Môi trường Thành cổ Quảng Trị (Hiện tại & 1972)** | **Đã xong** | Bố cục Thành cổ 104 m (4 cổng, tường khép kín, 4 pháo đài góc, hào nước, cầu đá, Đài tưởng niệm bát giác 4 lối lên & cây đèn đỏ 8,1 m, Tháp chuông, Nhà hành lễ, sông Thạch Hãn & Bến Vượt) + phiên bản 1972 đổ nát có hố bom, mưa mùa hè, ánh lửa cam đỏ. |
| **5** | **NPC và Dialogue** | **Đã xong** | `NpcCharacter`, `DialogueGraphSO` và `DialogueManager` hiển thị phụ đề tiếng Việt, điều kiện cờ và 3 lựa chọn nhị phân (Tiểu đội trưởng Hùng, Quân y Lan, Chiến sĩ Nam). |
| **6** | **Tương tác và Vật phẩm (Gameplay lõi)** | **Đã xong** | `Interactable` & `InteractionDetector` (`≤ 2,5 m` + dot product hướng nhìn), `CollectibleItem` và `HistoricalItemCatalog` gồm vật neo **Chiếc bi đông nhôm móp (`Item_A3_BiDongMop`)** cùng Bảng Kỷ vật. |
| **7** | **Mission và Story** | **Đã xong** | `MissionSO` & `MissionManager` hỗ trợ đủ 6 loại mục tiêu (`StoryBeat`, `Cutscene`, `Choice`, `Reach`, `Interact`, `Collect`), phát sự kiện qua `EventBus` và lưu vào `SaveService`. |
| **8** | **Cutscene và Hai dòng thời gian** | **Đã xong** | `TimelineCutsceneController` (`PlayableDirector` + `EraTransitionPlayableAsset`), `CitadelDualEraWorld` và 5 Điểm Ký Ức (`MP-01` đến `MP-05`, gồm `MP-02` gắn nhãn `RECONSTRUCTION` và `MP-05` khép lại Hồi 4 ngoài màn hình). |
| **9** | **Save/Load, Âm thanh và Tối ưu hóa Mobile** | **Đã xong** | `SaveService` (`return72_save.json` có `SaveVersion = 1` + đồng bộ Supabase), `AudioManager` 3 kênh âm lượng + bước chân theo mặt đất, giảm dung lượng `.glb` từ `593 MB` xuống `128 MB`, `LODGroup` + Billboard cho cây xa và tự động hạ RenderScale khi FPS < 50. |
| **10** | **Build iOS (iPhone 15 Plus) và Nghiệm thu thiết bị** | **Đang thực hiện / Kiểm tra trên máy thật** | Xuất bản build iOS qua `RETURN72 > iOS > 2. Build iPhone` ra `~/Builds/RETURN72_iOS` (`com.return72.quangtri`, ARM64, Metal), ký bằng Xcode và kiểm tra trực tiếp trên **iPhone 15 Plus** (FPS thực tế, thời gian tải < 15 giây, bộ nhớ < 1,5 GB), chuẩn bị bảo vệ đồ án. |

---

## 2. Tiêu chuẩn nghiệm thu mốc Vertical Slice & Bản Build iPhone 15 Plus

1. Hải di chuyển tự nhiên (đi, chạy, nhảy, cúi, quay người) trong Thành cổ với `ThirdPersonCamera` không xuyên tường.
2. Hệ thống hội thoại phân nhánh hoạt động với phụ đề tiếng Việt rõ dấu và ghi nhận 3 lựa chọn nhị phân.
3. Chiếc bi đông móp (`Item_A3_BiDongMop`) được nhặt lên thành công, xem lại được trong Bảng Kỷ vật và giữ nguyên khi chuyển nhiệm vụ / thời kỳ.
4. Lưu tiến độ ra `persistentDataPath/return72_save.json`, thoát và nạp lại đúng vị trí Hải, cờ lựa chọn, nhiệm vụ và vật phẩm; đồng bộ được với Supabase.
5. Chạy ổn định 60 FPS màn hình ngang trên **iPhone 15 Plus** mà không bị lỗi mất shader hay vượt ngưỡng bộ nhớ.

---

## 3. Các quyết định thiết kế đã chốt

| # | Vấn đề | Quyết định |
| :---: | :--- | :--- |
| **1** | **Tuổi chính thức của Hải** | **20 tuổi**: sinh viên Lịch sử xếp bút nghiên lên đường vào chiến trường Quảng Trị năm 1972. |
| **2** | **Danh tính Hải (Lock 01)** | **Quê Quảng Trị**, gia đình truyền thống bộ đội; năm 1972 giữ vai trò **trinh sát**. |
| **3** | **Giao diện HUD ở Hồi 4** | **Ẩn một phần**: ẩn thanh trạng thái và dòng nhiệm vụ, chỉ giữ gợi ý tương tác tối giản khi đến gần vật thể để tránh soft-lock. |
| **4** | **"Sức người" và "Sức mang"** | **Stamina** gắn với chạy nước rút và vác đồng đội. **Sức mang** giới hạn tối đa 1 vũ khí chính và số ít băng đạn/lựu đạn. |
| **5** | **Nền tảng đích Phase 10** | **iOS — iPhone 15 Plus** (thay cho mục tiêu build PC macOS ban đầu), dùng macOS Editor làm môi trường phát triển. |
| **6** | **Hầm Dinh tỉnh trưởng (`MP-02`)** | **RECONSTRUCTION** (tái dựng nghệ thuật dựa trên lời kể cựu chiến binh, gắn nhãn công khai trong thế giới 3D). |
| **7** | **Tôn trọng lịch sử** | Không máu me, không số sát thương/cấp độ kiểu MOBA, không biếm họa người lính phía bên kia; Hải hy sinh **ngoài màn hình** tại Cửa Tây (`MP-05`). |
