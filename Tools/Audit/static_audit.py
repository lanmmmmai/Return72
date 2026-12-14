"""Kiểm tra tĩnh RETURN 72: cờ nhiệm vụ có chỗ ghi, model được gọi có trong bản web, video đủ file.
Chạy: python3 Tools/Audit/static_audit.py  → Logs/audit_static.txt"""
import re, os, glob, sys
root = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
src = os.path.join(root, "Assets/_RETURN72")
cs = {p: open(p, encoding="utf-8", errors="ignore").read() for p in glob.glob(src + "/**/*.cs", recursive=True)
      if "/Editor/" not in p and "/Dev/" not in p}
allcode = "\n".join(cs.values())
out, bad = [], 0
def log(s): out.append(s)

# 1) Nhiệm vụ: từng mục tiêu phải có chỗ trong game làm cho xong.
ms = open(os.path.join(src, "Gameplay/Missions/MissionSO.cs"), encoding="utf-8").read()
consts = dict(re.findall(r'const string (\w+)\s*=\s*"([^"]+)"', allcode))
for mid, body in re.findall(r'(\w+)\.missionId = "([^"]+)"', ms) and []: pass
blocks = re.split(r'\.missionId = "', ms)[1:]
for b in blocks:
    mid = b.split('"')[0]
    log(f"\n== {mid}")
    for typ, tid in re.findall(r'type = MissionObjectiveType\.(\w+),.*?targetId = "([^"]+)"', b, re.S):
        others = allcode.replace(ms, "")
        ok = True; why = ""
        if typ in ("StoryBeat", "Choice"):
            if tid.startswith("activated_"):   # MemoryPoint ghi "activated_" + pointCode khi chạm
                ok = f'"{tid[10:]}"' in others; why = "Điểm Ký Ức ghi khi chạm"
            elif tid.startswith("binary_choice_"):
                n = tid.split("_")[2]; ok = f"binaryChoiceSlot = {n}" in others or f"binaryChoiceSlot={n}" in others
                why = f"lựa chọn {n}"
            else:
                names = [k for k, v in consts.items() if v == tid]
                ok = f'"{tid}"' in others or any(re.search(r'\b' + k + r'\b', others) for k in names)
                why = "có chỗ ghi cờ" if ok else "KHÔNG thấy chỗ nào ghi cờ"
        elif typ == "Cutscene":
            ok = f'"{tid}"' in others; why = "có MemoryPoint/cảnh gọi"
        elif typ == "Collect":
            ok = f'"{tid}"' in others or tid in consts.values(); why = "có chỗ trao vật"
        elif typ == "Interact":
            ok = f'"{tid}"' in others; why = "có vật tương tác"
        else:
            why = "đi tới vị trí"
        if not ok: bad += 1
        log(f"  {'OK ' if ok else 'LỖI'} {typ:9} {tid}  ({why})")

# 2) Model .glb được code gọi phải có trong bản web.
web_models = set(os.listdir(os.path.join(root, "Builds/itch/web/StreamingAssets/RETURN72Models")))
src_models = set(os.path.basename(p) for p in glob.glob(os.path.join(src, "Art/Models/**/*.glb"), recursive=True))
used = sorted(set(re.findall(r'"([\w\-]+\.glb)"', allcode)))
miss_web = [m for m in used if m not in web_models]
miss_src = [m for m in used if m not in src_models]
log(f"\n== Model: code gọi {len(used)} file, bản web có {len(web_models)} file")
for m in miss_web: log(f"  {'LỖI' if m in src_models else 'GHI CHÚ'} thiếu trong bản web: {m}{'' if m in src_models else ' (cũng không có trong Art/Models: code có chỗ dự phòng?)'}")
bad += sum(1 for m in miss_web if m in src_models)

# 3) Video.
vids = set(os.path.splitext(f)[0] for f in os.listdir(os.path.join(root, "Builds/itch/web/StreamingAssets/RETURN72Video")) if f.endswith(".mp4"))
want = ["V00-1","V00-2","V01","V02-1","V02-2","V02-3","V02-4","V03-1","V03-2","d39","d74"]
mv = [v for v in want if v not in vids]
log(f"\n== Video: {len(vids)}/11 trong bản web" + (f", thiếu {mv}" if mv else ""))
bad += len(mv)
man = open(os.path.join(root, "Assets/Resources/RETURN72VideoManifest.txt"), encoding="utf-8").read().split()
log(f"   danh sách trong game: {len(man)} mã")

log(f"\nTỔNG: {bad} lỗi")
os.makedirs(os.path.join(root, "Logs"), exist_ok=True)
open(os.path.join(root, "Logs/audit_static.txt"), "w", encoding="utf-8").write("\n".join(out))
print("\n".join(out))
