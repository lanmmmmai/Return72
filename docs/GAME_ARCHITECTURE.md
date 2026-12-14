# RETURN72 — Kiến trúc game (Phase 1)

Trạng thái: Đã duyệt (2026-11-11). Chưa có thay đổi nào trong project.

---

## 1. Mục tiêu kiến trúc

- **Engine:** Unity 6 (6000.6.7f1), URP 17.6.0, New Input System 1.20.1, C#.
- **Nền tảng ưu tiên:** PC (P0). Web (P1) và Mobile (P2) để sau.
- **Máy phát triển:** MacBook Air M2 16GB RAM. Ưu tiên hệ thống nhẹ, tối ưu draw call và GC, không để render hay logic kéo chậm hệ thống tản nhiệt thụ động (fanless).
- **Mục tiêu trước mắt (Vertical Prototype Slice):** Một phân đoạn chơi được hoàn chỉnh, gồm Hải, môi trường Thành cổ, một NPC, tương tác và một nhiệm vụ. Sau khi phần lõi ổn định mới mở rộng toàn bộ câu chuyện.

---

## 2. Nguyên tắc thiết kế

1. **Module hoá theo chức năng:** Mỗi module có thư mục riêng dưới `Assets/_RETURN72/`.
2. **Phân tách phụ thuộc:** Core không phụ thuộc vào Gameplay hay Narrative. Hai bên giao tiếp qua sự kiện (`EventBus`).
3. **Dữ liệu hóa qua ScriptableObject:** Cấu hình nhiệm vụ, hội thoại, mốc ký ức lưu dưới dạng ScriptableObject để chỉnh trong Editor mà không phải sửa code.
4. **Bảo toàn môi trường:** Không cài package mới, không đổi URP, giữ nguyên cấu hình Input System hiện có.
5. **Đơn giản hóa (YAGNI):** Không tạo framework dùng chung khi chưa có hai nơi cần đến nó.

---

## 3. Các tầng hệ thống

```mermaid
flowchart TD
    subgraph Core_Layer["3.1 Core (Hạ tầng cốt lõi)"]
        GM["GameManager\n(Boot, Menu, Playing, Cutscene, Paused)"]
        SL["SceneLoader\n(Async loading + transition screen)"]
        Save["SaveService\n(JSON persistence)"]
        EB["EventBus\n(Typed events communication)"]
    end

    subgraph Player_Layer["3.2 Player & Camera"]
        PC["PlayerController\n(CharacterController, Grounded, Slope)"]
        PI["PlayerInput\n(Reads existing InputActionAsset)"]
        PA["PlayerAnimation\n(Speed & state sync)"]
        Cam["ThirdPersonCamera\n(Custom script, anti-clip raycast)"]
    end

    subgraph Narrative_Layer["3.6 Narrative & World"]
        Story["StoryEvents & 5 Memory Points\n(MP-01 to MP-05)"]
        Timeline["Timeline & Cutscene Wrappers"]
        Choices["3 Binary Choices (Max 8 states)"]
    end

    subgraph Gameplay_Layer["3.3 & 3.4 Characters & Gameplay"]
        NPC["NPC Component & States"]
        Dialogue["Dialogue System (Node-based SO)"]
        Missions["Mission & Objective Evaluator"]
        Interact["Interaction Component (Sight & Distance)"]
        Collectibles["Collectibles (Anchor A3 Bi đông móp)"]
    end

    subgraph UI_Audio["3.7 UI & Audio"]
        HUD["HUD (Prompt, Dialogue, Quest alert)"]
        Audio["AudioManager (Music, SFX, Voice)"]
    end

    Core_Layer -.->|Events| Gameplay_Layer
    Core_Layer -.->|Events| Narrative_Layer
    Player_Layer --> Gameplay_Layer
    Gameplay_Layer --> Narrative_Layer
    Gameplay_Layer -.->|Events| UI_Audio
    Narrative_Layer -.->|Flags| Save
```

### 3.1 Core
- **GameManager:** Máy trạng thái cấp cao (`Boot`, `Menu`, `Playing`, `Cutscene`, `Paused`).
- **SceneLoader:** Tải scene bất đồng bộ (`AsyncOperation`), hiển thị màn hình chuyển cảnh nhẹ nhàng.
- **SaveService:** Lưu và đọc trạng thái dưới dạng JSON trong `Application.persistentDataPath`, có `SaveVersion` để đảm bảo tương thích ngược.
- **EventBus:** Sự kiện kiểu mạnh (typed generic C# events), dùng để báo hiệu giữa các hệ thống (ví dụ: `OnMissionCompleted`, `OnChoiceMade`).

### 3.2 Player
- **PlayerController:** Di chuyển góc nhìn thứ ba bằng `CharacterController`. Chọn `CharacterController` vì đơn giản, ổn định, không bị trôi vật lý như `Rigidbody`, kiểm soát tốt dốc hào và bậc đá.
- **PlayerInput:** Đọc trực tiếp `InputActionAsset` hiện có (`InputSystem_Actions.inputactions`), không tạo cấu hình mới.
- **PlayerAnimation:** Điều khiển Animator theo tốc độ di chuyển và trạng thái tiếp đất (`IsGrounded`).
- **Camera:** Camera third-person đơn giản tự viết bằng C# script (xoay theo chuột, bám sau lưng nhân vật, kiểm tra va chạm bằng SphereCast/Raycast để không xuyên qua tường thành). Dự án chưa có Cinemachine nên không cài thêm.

### 3.3 Characters
- **NPC:** Thành phần gắn lên nhân vật, có `NPC_ID`, trạng thái hoạt động và danh sách hội thoại tương ứng theo trạng thái câu chuyện.
- **Dialogue:** Hệ thống hội thoại dựa trên danh sách node trong ScriptableObject (`DialogueNodeSO`). Hỗ trợ kiểm tra điều kiện cờ (`FlagCondition`) và rẽ nhánh lựa chọn.
- **AI:** Để sau. Phase 1 chỉ chuẩn bị interface cơ bản cho NPC.

### 3.4 Gameplay
- **Missions:** Cấu trúc nhiệm vụ gồm danh sách các mục tiêu tuần tự hoặc song song.
  - Các loại mục tiêu: `StoryBeat`, `Cutscene`, `Choice`, `Reach`, `Interact`, `Collect`.
- **Interaction:** Tương tác theo khoảng cách và hướng nhìn (dot product góc nhìn), hiển thị gợi ý (prompt) khi đến gần.
- **Inventory:** Danh sách vật phẩm đơn giản.
- **Collectibles:** Vật phẩm lịch sử nhặt được. Vật neo A3 là **chiếc bi đông móp**, gắn liền xuyên suốt ba nhiệm vụ.

### 3.5 World
- **Environment, Terrain, Props, Lighting:** Phân chia theo từng khu vực địa lý của Thành cổ Quảng Trị, không chia vụn vặt theo từng asset riêng lẻ.
- **Quy ước:** Mỗi khu vực là một prefab gốc (`PF_Area_...`), bên trong chứa các cụm con tĩnh để tối ưu SRP Batcher.

### 3.6 Narrative
- **Timeline:** Unity PlayableDirector / Timeline phục vụ cutscene và chuyển cảnh điện ảnh.
- **Cutscenes:** Lớp bọc (wrapper) quanh Timeline để kích hoạt tự động từ nhiệm vụ hoặc sự kiện.
- **StoryEvents:** Các mốc câu chuyện chia làm hai dòng thời gian: 1972 và hiện tại.
- **Ký ức và Lựa chọn:** Ba lựa chọn nhị phân tạo tối đa 8 tổ hợp diễn biến tâm lý/câu chuyện. Mỗi lựa chọn là một cờ boolean được lưu trong `SaveService`. Không có điểm số đạo đức (moral score); kết cục lịch sử không bị bóp méo.
- **Memory Point (MP):** Năm điểm kết nối tâm linh/lịch sử:
  - `MP-01` Cửa Đông (Gateway, mở Hồi 1)
  - `MP-02` Hầm dinh tỉnh trưởng (Gateway, mở Hồi 2, vô điều kiện)
  - `MP-03` Bến Vượt (Echo, điểm vọng, neo chuyển tiếp trở về hiện tại 60–90 giây sau Hồi 2)
  - `MP-04` Góc Đông-Bắc (Gateway, mở Hồi 3 ở hiện tại)
  - `MP-05` Cửa Tây (Closure, khép lại hồi ức)

### 3.7 UI, Audio, VFX
- **UI:** HUD hiển thị gợi ý tương tác, khung hội thoại và bảng thông báo nhiệm vụ. Phase 1 chỉ dựng khung cơ bản.
- **Audio:** Quản lý nhạc nền và âm thanh theo các nhóm âm lượng (`Music`, `SFX`, `Voice`).
- **VFX:** Hiệu ứng hạt nhẹ (khói, bụi, mưa bom xa), để sau.

---

## 4. Luồng thực thi chính

1. **Khởi động:** `RT_Bootstrap` (Khởi tạo `GameManager`, `SaveService`, `EventBus`) → Menu → Tải `RT_ThanhCo_Prototype`.
2. **Vòng lặp chơi:** `Playing` → Tiếp cận khu vực/NPC → Nhận nhiệm vụ (`Mission`) → Kích hoạt mục tiêu (`Reach` / `Interact` / `Choice`) → Cập nhật tiến độ → Hoàn thành → Ghi nhận cờ trong `SaveService` → Tiếp tục `Playing`.

---

## 5. Kết quả kiểm tra môi trường kỹ thuật

1. **Cinemachine:** Đã kiểm tra `Packages/manifest.json` — **Hiện chưa có package Cinemachine**. Theo nguyên tắc dự án ("Nếu chưa, không cài thêm"), camera sẽ được tự phát triển bằng C# script nhẹ (`ThirdPersonCamera.cs`).
2. **Tài nguyên hiện có trong `Assets/`:** Đã xác minh có `InputSystem_Actions.inputactions`, `Readme.asset`, `Scenes/SampleScene.unity`, `Settings/` (URP Profiles) và `TutorialInfo/`. Toàn bộ tài nguyên này được giữ nguyên vẹn.
3. **Trạng thái Scene:** Chỉ có `SampleScene.unity` mẫu, không có thay đổi nào chưa lưu.
