#!/usr/bin/env python3
"""
Tạo nhạc nền + âm thanh chiến trường 45 giây (48 kHz, stereo WAV 16-bit) cho video quảng bá (Promo Trailer) RETURN 72,
trộn trực tiếp từ các bản nhạc & âm thanh trong game (Logs/capture_audio/*.f32) kèm nhịp trống trầm chuyển cảnh.
"""
import math
import struct
import wave
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CAP_AUD = ROOT / "Logs" / "capture_audio"
OUT_WAV = ROOT / "Logs" / "promo_trailer_audio.wav"
SR = 48000
DUR = 45.0
TOTAL_FRAMES = int(SR * DUR)


def read_f32_stereo(path: Path):
    raw = path.read_bytes()
    count = len(raw) // 4
    vals = struct.unpack(f"<{count}f", raw[: count * 4])
    frames = count // 2
    left = list(vals[0::2][:frames])
    right = list(vals[1::2][:frames])
    return left, right


def main():
    OUT_WAV.parent.mkdir(parents=True, exist_ok=True)
    l_out = [0.0] * TOTAL_FRAMES
    r_out = [0.0] * TOTAL_FRAMES

    # Ghép nối mượt 3 chương âm thanh thực tế của game:
    # 0–15s: V00-1 (mở đầu trầm lắng), 13–30s: V02-2 (cao trào chiến đấu), 28–45s: V03-2 (lắng đọng bi tráng)
    segments = [
        ("V00-1.f32", 0.0, 15.5, 1.0, 2.0, 1.18),
        ("V02-2.f32", 13.5, 30.5, 2.0, 2.0, 1.32),
        ("V03-2.f32", 28.5, 45.0, 2.0, 2.8, 1.25),
    ]

    for fname, t_start, t_end, fade_in, fade_out, gain in segments:
        fpath = CAP_AUD / fname
        if not fpath.exists():
            continue
        sl, sr_ch = read_f32_stereo(fpath)
        n_src = len(sl)
        if n_src == 0:
            continue
        i0 = int(t_start * SR)
        i1 = min(TOTAL_FRAMES, int(t_end * SR))
        seg_len = i1 - i0
        offset = int(1.2 * SR)  # bỏ 1.2s fade-in gốc của clip
        for k in range(seg_len):
            src_idx = (offset + k) % max(1, n_src - int(1.8 * SR))
            sec_in = k / SR
            sec_rem = (seg_len - k) / SR
            env = min(1.0, sec_in / max(0.05, fade_in), sec_rem / max(0.05, fade_out))
            l_out[i0 + k] += sl[src_idx] * gain * env
            r_out[i0 + k] += sr_ch[src_idx] * gain * env

    # Điểm nhấn trống trầm điện ảnh (cinematic taiko/sub boom) đúng các mốc chuyển cảnh chính của trailer
    hit_times = [0.2, 4.5, 8.5, 13.5, 18.5, 23.0, 28.0, 33.0, 38.0]
    for ht in hit_times:
        h0 = int(ht * SR)
        hlen = int(1.35 * SR)
        for k in range(hlen):
            idx = h0 + k
            if idx >= TOTAL_FRAMES:
                break
            t = k / SR
            # Tiếng trống trầm ấm 58Hz -> 34Hz tắt dần mượt, trang nghiêm
            freq = 34.0 + 26.0 * math.exp(-t * 7.5)
            boom = math.sin(2.0 * math.pi * freq * t) * math.exp(-t * 3.4) * 0.28
            overtone = math.sin(2.0 * math.pi * (freq * 2.0) * t) * math.exp(-t * 8.0) * 0.08
            val = boom + overtone
            l_out[idx] += val
            r_out[idx] += val

    # Chuẩn hóa biên độ an toàn (-1 dBFS) & fade-out 2.5s cuối
    peak = 1e-6
    for i in range(TOTAL_FRAMES):
        rem = (TOTAL_FRAMES - i) / SR
        master_env = min(1.0, (i / SR) / 0.8, rem / 2.4)
        l_out[i] *= master_env
        r_out[i] *= master_env
        a = max(abs(l_out[i]), abs(r_out[i]))
        if a > peak:
            peak = a

    norm = min(1.8, 0.88 / peak)
    pcm = bytearray(TOTAL_FRAMES * 4)
    for i in range(TOTAL_FRAMES):
        li = max(-32767, min(32767, int(l_out[i] * norm * 32767.0)))
        ri = max(-32767, min(32767, int(r_out[i] * norm * 32767.0)))
        struct.pack_into("<hh", pcm, i * 4, li, ri)

    with wave.open(str(OUT_WAV), "wb") as wf:
        wf.setnchannels(2)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(pcm)

    print(f"Đã tạo âm thanh trailer: {OUT_WAV} ({OUT_WAV.stat().st_size // 1024} KB, {DUR}s)")


if __name__ == "__main__":
    main()
