# RETURN72 — Hệ thống gameplay

Cập nhật: **2026-11-25**. Tài liệu đặc tả và theo dõi trạng thái triển khai thực tế (`chưa làm` / `đang làm` / `xong`) của toàn bộ các hệ thống trong project.

---

## Bảng tổng hợp trạng thái các hệ thống

| # | Hệ thống | File chính | Trạng thái |
| :---: | :--- | :--- | :---: |
| 1 | Hạ tầng sự kiện (`EventBus`) & `GameManager` | `Core/EventSystem/EventBus.cs`, `Core/GameManager/GameManager.cs` | **xong** |
| 2 | Lưu trữ cục bộ & Đồng bộ đám mây (`SaveService` + Supabase) | `Core/SaveSystem/SaveService.cs`, `Core/Auth/Return72SupabaseClient.cs` | **xong** |
| 3 | Chuyển cảnh & Màn hình tải tiếng Việt (`SceneLoader`) | `Core/SceneManager/SceneLoader.cs` | **xong** |
| 4 | Nhân vật Hải 2 thời kỳ (35 xương + `Animator` 7 trạng thái) | `Player/Animation/PlayerAnimation.cs`, `hai_2020.glb`, `hai_1972.glb` | **xong** |
| 5 | Điều khiển `PlayerController` + `ThirdPersonCamera` chống xuyên tường | `Player/Controller/PlayerController.cs`, `Player/Camera/ThirdPersonCamera.cs` | **xong** |
| 6 | Thể lực "Sức người" (Stamina), "Sức mang" & Phản hồi sinh tồn tôn nghiêm | `Player/Combat/PlayerSurvivalStats.cs`, `Player/Controller/MobileCombatSkillHUD.cs` | **xong** |
| 7 | Tương tác khoảng cách & góc nhìn (`Interactable` ≤ 2,5 m) | `Gameplay/Interaction/Interactable.cs` | **xong** |
| 8 | Hội thoại phân nhánh (`DialogueGraphSO`) & 3 lựa chọn nhị phân | `Characters/Dialogue/DialogueGraphSO.cs`, `Characters/Dialogue/DialogueManager.cs` | **xong** |
| 9 | Nhiệm vụ (`MissionSO` — 6 loại mục tiêu) | `Gameplay/Missions/MissionSO.cs` | **xong** |
| 10 | Kỷ vật lịch sử, Vật neo Bi đông móp A3 & Bảng Kỷ vật | `Gameplay/Inventory/HistoricalItemSO.cs`, `UI/PauseAndSettingsUI.cs` | **xong** |
| 11 | Thế giới Hai Thời Kỳ (2020s ↔ 1972), Sông Thạch Hãn, Tháp chuông, Nhà hành lễ | `World/Environment/CitadelDualEraWorld.cs`, `CitadelModelPlacer.cs` | **xong** |
| 12 | 5 Điểm Ký Ức (`MP-01`..`MP-05`) & Cutscene `PlayableDirector` | `Narrative/StoryEvents/MemoryPoint.cs`, `Narrative/Cutscenes/TimelineCutsceneController.cs` | **xong** |
| 13 | Âm thanh nền 2 thời kỳ, bước chân theo bề mặt & 3 thanh âm lượng | `Audio/AudioManager.cs` | **xong** |
| 14 | Menu Tạm dừng, Cài đặt đồ họa/camera/âm lượng/phụ đề & HUD Hồi 4 tối giản | `UI/PauseAndSettingsUI.cs`, `Player/Controller/MobileCombatSkillHUD.cs` | **xong** |
| 15 | Tối ưu Mobile (`LODGroup` + Billboard cây, cỏ quanh Hải, giảm ảnh `.glb`, Adaptive FPS) | `World/Environment/AdaptiveMobilePerformance.cs` | **xong** |
| 16 | Kiểm thử tự động trên Editor & Triển khai thực tế lên iPhone 15 Plus | `Editor/Return72AssetAndVerificationSuite.cs`, `Editor/Return72iOSBuild.cs` | **đang làm** |

---

## 1. Nhân vật chính & Khung xương Animation (`Trạng thái: xong`)

- **Hải (20 tuổi, quê Quảng Trị, sinh viên Lịch sử / chiến sĩ trinh sát năm 1972):**
  - Bản Hiện tại (`hai_2020.glb`): trang phục sinh viên tham quan Thành cổ.
  - Bản 1972 (`hai_1972.glb`): trang phục giải phóng quân đội mũ cối, đeo ba lô (`balo.glb`) và bi đông (`binhnuoc.glb`).
  - Khung xương Rigify 35 xương kèm `AC_Player_Hai.controller` và 7 chuyển động: `Idle`, `Walk`, `Run`, `Jump`, `Crouch`, `Carry`, `Interact`.
- **Tuyến nội dung lịch sử:** Hải hy sinh ngoài màn hình (off-screen) tại Cửa Tây (`MP-05`) ở Hồi 4 trong sự tôn nghiêm.

---

## 2. Điều khiển, Camera góc nhìn thứ ba & Sinh tồn (`Trạng thái: xong`)

- **`PlayerController` (`CharacterController`):** Đi bộ (`2 m/s`), Chạy (`5 m/s`), Cúi nấp (`1,25 m/s`, hạ chiều cao capsule xuống `1,15 m`), Vác đồng đội (`1,45 m/s`), Nhảy (`1,2 m`).
- **`ThirdPersonCamera`:** Tự viết bằng C# (không cài Cinemachine); chuột phải xoay + cuộn chuột zoom trên máy tính; kéo nửa phải màn hình xoay + chụm 2 ngón zoom trên điện thoại; tự bám theo sau lưng Hải và dùng `Physics.SphereCast` chống xuyên tường thành.
- **"Sức người" (Stamina) & "Sức mang":** Tiêu hao thể lực khi chạy nước rút hoặc vác đồng đội, tự hồi khi đứng/đi chậm. Giới hạn tối đa 1 vũ khí chính + tối đa 4 băng đạn + 2 lựu đạn.
- **Chiến đấu trinh sát & Phản hồi tôn nghiêm:** Đã loại bỏ hoàn toàn thanh máu có cấp độ và số sát thương bay lên kiểu MOBA; thay bằng rung nhẹ, âm thanh trầm và chớp đỏ sẫm mờ ở mép màn hình khi có chấn động pháo kích.

---

## 3. Tương tác — `Interactable` (`Trạng thái: xong`)

- Mọi vật phẩm kỷ vật, Điểm Ký Ức và NPC đều gắn `Interactable`.
- `InteractionDetector` kiểm tra khoảng cách `≤ 2,5 m` kết hợp `Vector3.Dot` hướng nhìn để phát `InteractionPromptEvent` hiển thị `[E] ...` trên máy tính hoặc làm sáng nút `Tương tác` trong vùng Safe Area của iPhone 15 Plus.

---

## 4. Hệ thống Hội thoại — `DialogueGraphSO` (`Trạng thái: xong`)

- Lưu trữ dưới dạng ScriptableObject (`DialogueGraphSO`) gồm danh sách node lời thoại, phụ đề tiếng Việt, điều kiện cờ (`requiredFlag` / `forbiddenFlag`), hành động đặt cờ / trao kỷ vật / mở nhiệm vụ / phát Cutscene và lựa chọn rẽ nhánh.
- Tích hợp công tắc bật/tắt phụ đề từ bảng Cài đặt.

---

## 5. Hệ thống Nhiệm vụ — `MissionSO` (`Trạng thái: xong`)

- Hỗ trợ đầy đủ 6 loại mục tiêu: `StoryBeat`, `Cutscene`, `Choice`, `Reach`, `Interact`, `Collect`.
- Cập nhật dòng nhiệm vụ trực tiếp lên HUD qua `EventBus` và ghi nhận tiến độ bền vững vào `SaveService`.

---

## 6. Vật phẩm lịch sử & Vật neo Bi đông móp A3 (`Trạng thái: xong`)

- **`Item_A3_BiDongMop` (Chiếc bi đông nhôm móp):** Kỷ vật neo gắn kết ba chặng ký ức từ công sự Cửa Đông, Hầm Dinh Tỉnh Trưởng tới Bến Vượt sông Thạch Hãn.
- Người chơi mở **Bảng "Kỷ vật"** bất cứ lúc nào để đọc mô tả lịch sử và nguồn tư liệu hiện vật.

---

## 7. Hai dòng thời gian, 5 Điểm Ký Ức & Cutscene `PlayableDirector` (`Trạng thái: xong`)

- **3 lựa chọn nhị phân (8 tổ hợp cờ tâm lý):** Đặt tại cuộc trò chuyện với Tiểu đội trưởng Hùng (lựa chọn #1), Y tá Quân y Lan (lựa chọn #2) và Chiến sĩ liên lạc Nam (lựa chọn #3); không tính điểm đạo đức, không làm sai lệch lịch sử.
- **5 Điểm Ký Ức (`MemoryPoint`):**
  1. `MP-01` Cửa Đông (`Gateway`, mở Hồi 1).
  2. `MP-02` Hầm Dinh Tỉnh Trưởng (`Gateway`, mở Hồi 2, gắn nhãn **`RECONSTRUCTION`** phía ngoài Cổng Tây gần sông Thạch Hãn).
  3. `MP-03` Bến Vượt (`Echo`, tự động đưa người chơi trở về hiện tại sau 65 giây — nằm trong khung 60–90 giây).
  4. `MP-04` Góc Đông Bắc (`Gateway`, mở Hồi 3 ở hiện tại).
  5. `MP-05` Cửa Tây (`Closure`, khép lại Hồi 4).
- **Cutscene:** Điều khiển bằng `UnityEngine.Playables.PlayableDirector` (`TimelineCutsceneController` + `EraTransitionPlayableAsset`).

---

## 8. Âm thanh, Giao diện Tiện ích & HUD Hồi 4 (`Trạng thái: xong`)

- **`AudioManager`:** Tách riêng 3 kênh âm lượng (`Nhạc nền`, `Hiệu ứng`, `Lời thoại`); hòa âm nền Hiện tại (gió, chim, nước hào) ↔ nền 1972 (pháo xa, máy bay, mưa, lửa); tiếng bước chân thay đổi theo mặt đất (gạch/đá, cỏ, bùn).
- **`PauseAndSettingsUI`:** Menu Tạm dừng (`Tiếp tục` / `Bảng Kỷ vật` / `Cài đặt` / `Lưu tiến độ` / `Thoát`), chỉnh chất lượng đồ họa, độ nhạy camera, âm lượng, phụ đề.
- **HUD Hồi 4:** Tự động ẩn thanh trạng thái, Sức mang và dòng nhiệm vụ khi `CurrentAct == 4`, chỉ giữ gợi ý tương tác tối giản.

---

## 9. Lưu dữ liệu (`SaveService`) & Tối ưu Hiệu năng Mobile (`Trạng thái: xong`)

- **`SaveService`:** Tuần tự hóa JSON tại `Application.persistentDataPath/return72_save.json` với `SaveVersion = 1` (vị trí & hướng nhìn Hải, thời kỳ, Hồi, cờ lựa chọn, nhiệm vụ, kỷ vật A3, trạng thái NPC) và đồng bộ lên bảng tiến độ Supabase.
- **`AdaptiveMobilePerformance`:** Tự hạ `renderScale` và `shadowDistance` khi FPS < 50 kéo dài, tự nâng lại khi FPS ổn định; gắn `LODGroup` + Billboard 4 tam giác cho cây ở xa; bật GPU Instancing; sinh cỏ chi tiết chỉ trong bán kính `16 m` quanh Hải; thay mọi `MeshCollider` > 20.000 tam giác bằng `BoxCollider`; nén ảnh nhúng trong 66 file `.glb` giúp giảm dung lượng thư mục model từ `593 MB` xuống `128 MB`.
