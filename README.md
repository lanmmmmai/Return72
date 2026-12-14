# RETURN 72 — 81 Ngày Đêm Bảo Vệ Thành Cổ Quảng Trị (1972)

**RETURN 72** là trò chơi điện tử 3D lịch sử – phiêu lưu – hành động góc nhìn thứ ba, phát triển trên **Unity 6 (URP, C#)**, tái hiện song song hai dòng thời gian tại **Thành cổ Quảng Trị**: không gian di tích thanh bình hiện tại (2020s) và chiến trường mùa hè đỏ lửa năm 1972.

> **Đồ án tốt nghiệp đại học**  
> **Sinh viên thực hiện:** Đoàn Mai Lan — Khoa Công nghệ thông tin, Trường Đại học Đại Nam (Khóa 17)

---

## Tính năng nổi bật

- **Không gian song hành Hai Thời Kỳ (`CitadelDualEraWorld`):**
  - **Hiện tại (2020s):** Đài tưởng niệm trung tâm, Bảo tàng Thành cổ, tháp chuông, cầu đá, hồ sen và không gian công viên tưởng niệm.
  - **Mùa hè năm 1972:** Tái hiện gạch vồ đổ nát ám khói, hố bom, công sự bao cát, hầm chỉ huy, bến vượt sông Thạch Hãn, pháo sáng đèn dù và mưa bão mùa hè.
- **Cốt truyện theo Hồi & Lựa chọn nhị phân:**
  - Hành trình qua các hồi nhiệm vụ (`Mission_A1_KyUcBiDong`, `Mission_A2_HanhTrinh81NgayDem`, `Mission_A3_GocDongBacVaCuaTay`, cùng chế độ *Trinh sát* và *Đồng đội*).
  - Hệ thống 3 lựa chọn nhị phân tạo nên 8 tổ hợp ký ức, gắn nhãn mức độ tư liệu lịch sử rõ ràng.
  - **Bảng Kỹ Năng & Mảnh Ký Ức Rời Rạc:** Hoàn thành từng hồi nhận điểm kỹ năng, mảnh ký ức, bảng tổng kết phần thưởng và phát video tư liệu/cắt cảnh.
- **Hệ thống chiến đấu 1972 thời gian thực (`BattlefieldCombat1972`):**
  - Điều khiển nhân vật chính **Hải** (bắn điểm xạ, ném lựu đạn, cúi nấp, chạy nước rút) cùng sự đồng hành dẫn chuyện của **Saly**.
  - AI bộ binh hai phe (tìm chỗ nấp, bọc sườn, ném lựu đạn), cơ giới (**xe tăng M48**, **thiết giáp M113**), **máy bay cường kích bổ nhào ném bom** và **pháo kích định kỳ**.

---

## Công nghệ sử dụng

| Thành phần | Phiên bản / Công nghệ |
|---|---|
| **Engine** | Unity `6000.6.7f1` |
| **Render Pipeline** | Universal Render Pipeline (URP `17.6.0`) |
| **Ngôn ngữ** | C# |
| **Nạp mô hình 3D** | `com.unity.cloud.gltfast` (`6.14.1`) chuẩn `.glb` |
| **Điều khiển & UI** | `com.unity.inputsystem` (`1.20.1`), `com.unity.ugui` (`2.6.0`) |
| **Backend / AI (mở rộng)** | Supabase Edge Functions (`Tools/Supabase/`) |
| **Nền tảng** | Desktop (macOS), WebGL, Mobile (iOS / Android) |

---

## Cấu trúc thư mục chính

```text
RETURN72/
├── Assets/
│   ├── _RETURN72/
│   │   ├── Art/                # Mô hình 3D (.glb), UI, vật liệu
│   │   ├── Audio/              # Âm thanh nền và hiệu ứng chiến trường
│   │   ├── Characters/         # Cấu hình nhân vật (Hải, Saly, bộ đội, địch)
│   │   ├── Core/               # GameManager, SaveService, EventBus, Graphics
│   │   ├── Dev/                # Công cụ quay video/trailer & test tự động
│   │   ├── Editor/             # Script build & kiểm định trong Unity Editor
│   │   ├── Gameplay/           # Hệ thống chiến đấu 1972, nhiệm vụ
│   │   ├── Narrative/          # Điểm ký ức (MemoryPoint), hội thoại, lựa chọn
│   │   ├── Player/             # PlayerController, Camera, HUD, Animation
│   │   ├── Scenes/             # Scene chính của trò chơi
│   │   ├── UI/                 # Giao diện kỹ năng, hỏi đáp Saly, cài đặt
│   │   └── World/              # Dựng môi trường Thành cổ 2 thời kỳ
│   └── StreamingAssets/
│       └── RETURN72Video/      # 11 video cắt cảnh & tư liệu trong game (.mp4)
├── Data/                       # Dữ liệu kịch bản / cấu hình game
├── ProjectSettings/            # Thiết lập dự án Unity 6
├── Packages/                   # Danh sách gói UPM (manifest.json)
├── Tools/
│   ├── Audit/                  # Script kiểm tra tĩnh (static_audit.py)
│   ├── Blender/                # File nguồn & script xử lý mô hình .blend/.glb
│   ├── Supabase/               # Edge functions & dữ liệu hỏi đáp Saly
│   └── Video/                  # Pipeline dựng video & trailer 3D
└── docs/                       # Tài liệu kiến trúc, lộ trình và kịch bản
```

---

## Hướng dẫn clone và chạy dự án

### 1. Yêu cầu môi trường
- **Unity Hub** & **Unity `6000.6.7f1`**
- **Git** và **Git LFS** (bắt buộc để tải đầy đủ các mô hình 3D `.glb`)

### 2. Clone repository kèm Git LFS

```bash
git lfs install
git clone https://github.com/lanmmmmai/return72.git
cd return72
git lfs pull
```

### 3. Mở bằng Unity
1. Mở **Unity Hub** → **Add** → chọn thư mục `return72`.
2. Mở dự án bằng đúng phiên bản **Unity `6000.6.7f1`**.
3. Chờ Unity import packages/assets và mở scene chính trong `Assets/_RETURN72/Scenes/`.

### 4. Kiểm tra nhanh tài nguyên (tùy chọn)

```bash
python3 Tools/Audit/static_audit.py
```
