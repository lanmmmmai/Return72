# RETURN72 — Cấu trúc thư mục (Phase 1)

Trạng thái: Đã duyệt (2026-11-11). Phase 1 không tạo file code. Các thư mục bên dưới được tạo từ Phase 2 trở đi.

---

## 1. Cây thư mục đề xuất

```text
Assets/
└── _RETURN72/
    ├── Core/
    │   ├── GameManager/
    │   ├── SceneManager/
    │   ├── SaveSystem/
    │   └── EventSystem/
    ├── Player/
    │   ├── Controller/
    │   ├── Camera/
    │   ├── Animation/
    │   └── Combat/
    ├── Characters/
    │   ├── NPC/
    │   ├── Dialogue/
    │   └── AI/
    ├── Gameplay/
    │   ├── Missions/
    │   ├── Interaction/
    │   ├── Inventory/
    │   └── Collectibles/
    ├── World/
    │   ├── Environment/
    │   ├── Terrain/
    │   ├── Props/
    │   └── Lighting/
    ├── Narrative/
    │   ├── Timeline/
    │   ├── Cutscenes/
    │   └── StoryEvents/
    ├── UI/
    ├── Audio/
    ├── VFX/
    ├── Art/
    └── Scenes/
```

---

## 2. Quy ước đặt tên

- **Script C#:** `PascalCase`, tên file khớp chính xác với tên class bên trong (ví dụ: `PlayerController.cs`, `SaveService.cs`).
- **Scene:** Tiền tố `RT_<Khu vực>_<Mục đích>`, ví dụ: `RT_Bootstrap.unity`, `RT_ThanhCo_Prototype.unity`.
- **ScriptableObject dữ liệu:** Tiền tố theo phân loại chức năng:
  - `Mission_<TênNhiệmVụ>` (ví dụ: `Mission_A1_VuotSong`)
  - `Dialogue_<TênNhânVật_SốThứTự>` (ví dụ: `Dialogue_TieuDoiTruong_01`)
  - `MP_<MãĐiểmKýỨc>` (ví dụ: `MP_01_CuaDong`, `MP_02_HamDinhTinhTruong`)
  - `Item_<TênVậtPhẩm>` (ví dụ: `Item_A3_BiDongMop`)
- **Prefab:** Tiền tố `PF_<Tên>`, ví dụ: `PF_Player_Hai`, `PF_NPC_DongDoi`, `PF_Area_CuaDong`.
- **Ký tự:** Tuyệt đối không dùng dấu cách hoặc tiếng Việt có dấu trong tên file và thư mục.

---

## 3. Scene đề xuất cho phân đoạn chơi đầu tiên (Prototype)

1. **`RT_Bootstrap`:** Scene khởi động nhẹ nhất có thể, chứa `GameManager`, `EventBus` và `SaveService`, không chứa bất kỳ đồ họa hay gameplay nào; tự động chuyển sang scene chơi.
2. **`RT_ThanhCo_Prototype`:** Phân đoạn chơi mẫu hoàn chỉnh gồm:
   - Một đoạn cổng thành và sân nhỏ (dựng từ primitive hoặc greybox URP).
   - Nhân vật Hải với góc nhìn thứ ba.
   - Một NPC giao tiếp được qua hội thoại hai nhánh.
   - Một vật phẩm nhặt được (chiếc bi đông móp A3).
   - Một nhiệm vụ mẫu hoàn chỉnh mục tiêu và lưu cờ thành công.

---

## 4. Danh sách thay đổi dự kiến (Chờ duyệt)

| Hành động | Đối tượng | Ghi chú |
| :--- | :--- | :--- |
| **Tạo 4 file Markdown** | Thư mục gốc project | `GAME_ARCHITECTURE.md`, `PROJECT_STRUCTURE.md`, `GAMEPLAY_SYSTEMS.md`, `DEVELOPMENT_ROADMAP.md` |
| **Tạo cây thư mục rỗng** | `Assets/_RETURN72/` | Chỉ tạo khi được bạn duyệt |
| **Tạo scene** | `RT_Bootstrap`, `RT_ThanhCo_Prototype` | Chỉ khi bước sang Phase 2 hoặc Phase 4 |
| **Không sửa đổi** | Mọi asset, script, package, URP, Input System đã có | Giữ nguyên 100% |
| **Không cài đặt** | Package mới (kể cả Cinemachine) | Tuân thủ nghiêm ngặt ràng buộc kỹ thuật |

---

## 5. Việc đã kiểm tra trước khi tạo thư mục

- [x] Đã liệt kê toàn bộ `Assets/` hiện tại: Chưa có thư mục `_RETURN72/`. Các thư mục template gốc (`TutorialInfo`, `Settings`, `Scenes`) hoàn toàn sạch và an toàn.
- [x] Đã kiểm tra `Packages/manifest.json`: Không có Cinemachine.
- [x] Đã kiểm tra trạng thái Editor: Không có scene hay file nào chưa lưu cần xử lý trước khi tạo cấu trúc mới.
