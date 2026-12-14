#!/usr/bin/env python3
"""
Tạo GIỌNG TẠM cho thoại RETURN 72 bằng giọng tiếng Việt "Linh" của macOS (lệnh `say`).
Chỉ để thử nhịp khi chưa thu giọng thật; thay file trong Assets/Resources/RETURN72Voice bằng giọng thu cùng tên là xong.

  1. Unity: RETURN72 → Xuất danh sách giọng tạm  (ra Logs/voice_manifest.tsv)
  2. <python có numpy + soundfile> Tools/Voice/make_temp_voices.py [--rate 165]

Mỗi câu: say → AIFF → mono, cắt lặng đầu/cuối, cân −20 dB RMS, ghi OGG (ghi từng khúc 4096 mẫu).
File cũ không còn trong danh sách sẽ bị xoá (câu đã sửa lời).
"""
import subprocess, sys, tempfile
from pathlib import Path
import numpy as np
import soundfile as sf

ROOT = Path(__file__).resolve().parents[2]
MANIFEST = ROOT / "Logs" / "voice_manifest.tsv"
OUT = ROOT / "Assets" / "Resources" / "RETURN72Voice"
RATE = int(sys.argv[sys.argv.index("--rate") + 1]) if "--rate" in sys.argv else 165

def trim(x, sr, thr_db=-45.0, pad=0.08):
    env = np.abs(x)
    thr = 10 ** (thr_db / 20.0) * max(1e-9, env.max())
    idx = np.where(env > thr)[0]
    if len(idx) == 0:
        return x
    a = max(0, idx[0] - int(pad * sr)); b = min(len(x), idx[-1] + int(pad * sr))
    return x[a:b]

def main():
    rows = [l.split("|", 2) for l in MANIFEST.read_text(encoding="utf-8").splitlines() if l.strip()]
    OUT.mkdir(parents=True, exist_ok=True)
    keep = set()
    with tempfile.TemporaryDirectory() as td:
        for i, (key, speaker, text) in enumerate(rows, 1):
            keep.add(key)
            dst = OUT / f"{key}.ogg"
            if dst.exists():
                continue
            aiff = Path(td) / f"{key}.aiff"
            subprocess.run(["say", "-v", "Linh", "-r", str(RATE), "-o", str(aiff), text], check=True)
            x, sr = sf.read(aiff, always_2d=True)
            x = trim(x.mean(1), sr)
            rms = np.sqrt(np.mean(x ** 2)) or 1e-9
            x = x * (10 ** (-20 / 20) / rms)
            pk = np.max(np.abs(x))
            if pk > 0.95:
                x *= 0.95 / pk
            with sf.SoundFile(dst, "w", sr, 1, format="OGG", subtype="VORBIS") as f:
                for j in range(0, len(x), 4096):
                    f.write(x[j:j + 4096])
            print(f"[{i}/{len(rows)}] {key} {speaker}: {len(x)/sr:.1f}s")
    removed = 0
    for f in OUT.glob("v_*.ogg"):
        if f.stem not in keep:
            f.unlink(); removed += 1
            meta = f.with_suffix(".ogg.meta")
            if meta.exists(): meta.unlink()
    print(f"Xong: {len(keep)} câu, xoá {removed} file cũ → {OUT}")

if __name__ == "__main__":
    main()
