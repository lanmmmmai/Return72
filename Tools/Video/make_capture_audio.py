#!/usr/bin/env python3
"""
Trộn tiếng cho 11 video mốc tái dựng (Return72VideoCapture) từ chính âm thanh của game, vì Unity chạy -batchmode
không mở thiết bị âm thanh nên không thu được tiếng trực tiếp.
Mỗi video 20 giây: nền chiến trường 1972 + nhạc của Hồi + vài tiếng pháo xa; mở 1 giây, đóng 1,5 giây.
Ra Logs/capture_audio/<mã>.f32 (float32 xen kẽ, 48000 Hz, stereo) cho bước quay đọc vào.
  <python có numpy + soundfile> Tools/Video/make_capture_audio.py
"""
import zlib
from pathlib import Path
import numpy as np
import soundfile as sf

ROOT = Path(__file__).resolve().parents[2]
AUD = ROOT / "Assets" / "Resources" / "RETURN72Audio"
OUT = ROOT / "Logs" / "capture_audio"   # không để Temp: Unity xoá Temp lúc mở
SR, SEC = 48000, 20.0
N = int(SR * SEC)

# mã -> Hồi (khớp bảng Shots trong Return72VideoCapture.cs)
SHOTS = {"V00-1": 1, "V00-2": 1, "V01": 1, "V02-1": 1, "V02-2": 2, "V02-3": 2, "V02-4": 2,
         "V03-1": 2, "V03-2": 3, "d39": 2, "d74": 3}
MUSIC = {1: "music_1972_act1", 2: "music_1972_act2", 3: "music_1972"}


def load(name):
    x, sr = sf.read(AUD / f"{name}.ogg", dtype="float32", always_2d=True)
    if x.shape[1] == 1:
        x = np.repeat(x, 2, axis=1)
    x = x[:, :2]
    if sr != SR:  # nội suy tuyến tính là đủ cho tiếng nền
        t = np.arange(int(len(x) * SR / sr)) * (sr / SR)
        x = np.stack([np.interp(t, np.arange(len(x)), x[:, c]) for c in range(2)], axis=1).astype(np.float32)
    return x


def segment(x, start, n):
    reps = int(np.ceil((start + n) / len(x))) + 1
    return np.tile(x, (reps, 1))[start:start + n]


def rms(x):
    return float(np.sqrt(np.mean(x ** 2)) + 1e-9)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    amb = load("amb_1972")
    arts = [load(n) for n in ("artillery_distant", "artillery_distant_2", "artillery_distant_3", "artillery_distant_4")]
    music = {a: load(m) for a, m in MUSIC.items()}
    for code, act in SHOTS.items():
        rng = np.random.default_rng(zlib.crc32(code.encode()))
        mix = segment(amb, int(rng.integers(0, len(amb))), N) * (0.10 / rms(amb))
        m = music[act]
        mix += segment(m, int(rng.integers(0, max(1, len(m) - N))), N) * (0.055 / rms(m))
        for _ in range(int(rng.integers(3, 6))):
            a = arts[int(rng.integers(0, len(arts)))]
            at = int(rng.uniform(1.5, 16.5) * SR)
            seg = a[: N - at] * (rng.uniform(0.06, 0.12) / rms(a[: SR * 2]))
            mix[at:at + len(seg)] += seg
        env = np.minimum(1.0, np.minimum(np.arange(N) / SR / 1.0, (N - np.arange(N)) / SR / 1.5))
        mix *= env[:, None]
        peak = float(np.abs(mix).max())
        if peak > 0.89:
            mix *= 0.89 / peak
        mix.astype("<f4").tofile(OUT / f"{code}.f32")
        print(f"{code}: Hồi {act}, đỉnh {min(peak, 0.89):.2f}, RMS {rms(mix):.3f}")


if __name__ == "__main__":
    main()
