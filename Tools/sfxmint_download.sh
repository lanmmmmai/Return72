#!/bin/bash
# Tải hiệu ứng âm thanh CC0 từ SFXMint vào Assets/Resources/RETURN72Audio cho AudioManager.
# Cần API key của tài khoản SFXMint miễn phí (3 lượt tải/ngày, mua gói để tải nhiều hơn).
# Key KHÔNG để trong project: đặt biến SFXMINT_API_KEY hoặc ghi vào ~/.config/sfxmint/key
# Chạy lại mỗi ngày: file đã có sẽ được bỏ qua, script dừng khi hết lượt (HTTP 429).
set -u
cd "$(dirname "$0")/.." || exit 1
OUT="Assets/Resources/RETURN72Audio"
mkdir -p "$OUT"

KEY="${SFXMINT_API_KEY:-}"
if [ -z "$KEY" ] && [ -f "$HOME/.config/sfxmint/key" ]; then KEY="$(tr -d '[:space:]' < "$HOME/.config/sfxmint/key")"; fi
if [ -z "$KEY" ]; then
  echo "Chưa có API key. Tạo tài khoản miễn phí ở https://sfxmint.com, tạo key trong Dashboard, rồi chạy:"
  echo "  mkdir -p ~/.config/sfxmint && pbpaste > ~/.config/sfxmint/key"
  exit 1
fi

# Thứ tự ưu tiên (tên file trong game = slug trên SFXMint)
SOUNDS=(
  "amb_present=river-ambience-01"
  "amb_1972=battlefield-ambience-07"
  "artillery_distant=artillery-06"
  "step_stone=footsteps-stone-10"
  "step_grass=footsteps-grass-05"
  "step_mud=footsteps-single-18"
  "relic_pickup=ui-chime-114"
  "era_echo=temple-bell-03"
  "plane_flyby=airplane-engine-02"
)

MANIFEST="$OUT/SFXMINT_SOURCES.txt"
[ -f "$MANIFEST" ] || printf "Âm thanh từ SFXMint (https://sfxmint.com), giấy phép CC0 1.0.\n\n" > "$MANIFEST"

for pair in "${SOUNDS[@]}"; do
  name="${pair%%=*}"; slug="${pair#*=}"
  dest="$OUT/$name.wav"
  if ls "$OUT/$name".* 2>/dev/null | grep -v "\.meta$" | grep -q .; then echo "Đã có: $name"; continue; fi
  tmp="$(mktemp)"
  code=$(curl -sL -o "$tmp" -w "%{http_code}" -H "Authorization: Bearer $KEY" "https://sfxmint.com/dl/$slug.wav")
  if [ "$code" = "429" ]; then
    echo "Hết lượt tải hôm nay ($name chưa tải). Chạy lại vào ngày mai hoặc mua gói."; cat "$tmp"; echo; rm -f "$tmp"; break
  fi
  if [ "$code" != "200" ] || [ "$(head -c 4 "$tmp")" != "RIFF" ]; then
    echo "Lỗi tải $slug (HTTP $code)"; head -c 300 "$tmp"; echo; rm -f "$tmp"; continue
  fi
  mv "$tmp" "$dest"; chmod 644 "$dest"
  echo "$name.wav <- https://sfxmint.com/sounds/$slug  sha256=$(shasum -a 256 "$dest" | cut -d' ' -f1)" >> "$MANIFEST"
  echo "Đã tải: $name ($slug)"
done
