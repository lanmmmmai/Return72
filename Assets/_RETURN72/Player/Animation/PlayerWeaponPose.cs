using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using RETURN72.Core;
using UnityEngine;

namespace RETURN72.Player
{
    /// <summary>
    /// Tư thế cầm vũ khí của Hải (năm 1972), chồng lên Legacy Animation trong LateUpdate:
    /// - Bắn súng: giơ súng lên ngắm (hai tay đưa ra trước đỡ súng), giật lùi + lửa đầu nòng mỗi phát, hạ súng sau ~2,5 giây.
    /// - Lựu đạn: bấm G để vào chế độ ngắm (tay cầm lựu đạn giơ ra sau, hiện đường bay + vòng điểm rơi),
    ///   bấm G/chuột trái để ném (vung tay, quả lựu đạn bay theo đường cong rồi nổ), chuột phải/Esc để hủy.
    /// Súng gắn sẵn trên mesh hai_1972 (dính vào chân phải) được ẩn khi đang cầm súng rời sungchinh.glb trên tay.
    /// Cánh tay của mô hình chỉ gắn vào xương upper_arm (tay cứng, không gập khuỷu) nên chỉ xoay xương vai.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerWeaponPose : MonoBehaviour
    {
        public static PlayerWeaponPose Active { get; private set; }

        // ---- trạng thái cho UI / playtest
        public bool IsBound => armR != null && armL != null;
        public bool GrenadeAiming => mode == Mode.GrenadeAim;
        public bool RifleRaised => aimWeight > 0.6f && mode == Mode.Rifle;
        public bool RifleModelReady => rifle != null;
        public bool WantsShoulderCamera => IsBound && (mode == Mode.Rifle || mode == Mode.GrenadeAim || mode == Mode.Throwing);
        public int HiddenBakedTriangles { get; private set; }
        public Vector3 GrenadeTarget => grenadeTarget;
        public static bool EscapeConsumedThisFrame => Time.frameCount == escFrame;
        public static int GrenadesExploded { get; private set; }
        public string DebugMode => mode.ToString();

        private enum Mode { None, Rifle, GrenadeAim, Throwing }
        private Mode mode = Mode.None;

        private Transform modelRoot, armR, armL;
        private Vector3 handLocalR, handLocalL;         // bàn tay (phần mesh thật) trong hệ xương upper_arm
        private Vector3 shoulderLocalR, shoulderLocalL; // khớp vai thật của mesh (xương bị lệch ra sau ~0,1 m)
        private Vector3 restPosR, restPosL;
        private Quaternion restRotR, restRotL;
        public bool ArmsRigged { get; private set; }
        /// <summary>Mô hình Hải dựng lại (lưới liền, súng đã tách, tay có khuỷu): tay theo hoạt ảnh, tư thế súng dùng IK hai đoạn.</summary>
        public bool RebuiltModel { get; private set; }
        /// <summary>Độ gập khuỷu tay phải lần IK gần nhất (0 = duỗi thẳng).</summary>
        public float ElbowBendDeg { get; private set; }
        private Transform foreR, foreL, handBoneR, handBoneL;
        public int RiggedArmVertices { get; private set; }
        private SkinnedMeshRenderer body;
        private Mesh bodyMesh;
        private int[][] fullTris, noRifleTris;
        private bool bakedRifleHidden;

        private GameObject rifle;                    // sungchinh.glb (khi cầm trên tay)
        private bool rifleLoading;
        private GameObject heldGrenade;
        private LineRenderer arcLine, ringInner, ringBlast;
        private GameObject targetDisc;

        private float aimWeight, holdTimer, kick, throwT;
        private Vector3 aimDir = Vector3.forward;
        private Vector3 grenadeTarget;
        private float rangeOffset;
        private bool releasedThisThrow;
        private static int escFrame = -10;

        // Kích thước súng sungchinh.glb (hệ Unity sau khi glTFast đổi trục): nòng hướng -X, báng +X, ốp cầm ở +0.14.
        private static readonly Vector3 RifleGripLocal = new Vector3(0.14f, 0.08f, 0f);
        private static readonly Vector3 RifleMuzzleLocal = new Vector3(-0.456f, 0.185f, 0f);
        private const float RifleLengthMeters = 0.88f;

        private const float GrenadeMinRange = 3f, GrenadeMaxRange = 24f;
        public const float GrenadeBlastRadius = 8.5f;

        // ---------------------------------------------------------------- gắn với mô hình
        public void Bind(GameObject visualRoot)
        {
            Unbind();
            if (visualRoot == null) return;
            modelRoot = visualRoot.transform;

            body = null;
            foreach (var smr in visualRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.sharedMesh == null) continue;
                if (body == null || smr.sharedMesh.vertexCount > body.sharedMesh.vertexCount) body = smr;
            }
            if (body == null) return;

            Transform handR = null, handL = null;
            int iArmR = -1, iArmL = -1, iHandR = -1, iHandL = -1;
            var bones = body.bones;
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null) continue;
                switch (bones[i].name)
                {
                    case "upper_arm.R": armR = bones[i]; iArmR = i; break;
                    case "upper_arm.L": armL = bones[i]; iArmL = i; break;
                    case "hand.R": handR = bones[i]; iHandR = i; break;
                    case "hand.L": handL = bones[i]; iHandL = i; break;
                    case "forearm.R": foreR = bones[i]; break;
                    case "forearm.L": foreL = bones[i]; break;
                }
            }
            if (armR == null || armL == null || handR == null || handL == null) { armR = armL = null; return; }

            var bp = body.sharedMesh.bindposes;
            // Điểm vai/bàn tay của phần tay thật trên mesh (đo trong Blender, hệ mesh Unity = (-x, z, -y) của Blender).
            shoulderLocalR = bp[iArmR].MultiplyPoint3x4(new Vector3(0.22f, 0.46f, 0.05f));
            handLocalR = bp[iArmR].MultiplyPoint3x4(new Vector3(0.2476f, -0.092f, 0.1236f));
            shoulderLocalL = bp[iArmL].MultiplyPoint3x4(new Vector3(-0.25f, 0.46f, -0.22f));
            handLocalL = bp[iArmL].MultiplyPoint3x4(new Vector3(-0.3052f, -0.184f, -0.1188f));
            restRotR = BindLocalRotation(bp, bones, iArmR, out restPosR);
            restRotL = BindLocalRotation(bp, bones, iArmL, out restPosL);

            handBoneR = handR; handBoneL = handL;
            // Bản dựng lại: mesh "Char_Body" ít đỉnh, không còn súng dính và tay đã gắn xương thật.
            RebuiltModel = foreR != null && foreL != null
                && (body.sharedMesh.name.Contains("Char_Body") || body.sharedMesh.vertexCount < 15000);
            if (RebuiltModel)
            {
                ArmsRigged = false; HiddenBakedTriangles = 0; RiggedArmVertices = 0;
            }
            else
            {
                PrepareBakedRifleHide();
                ArmsRigged = RigArms(iArmR, iArmL);
            }
            var pc = GetComponent<PlayerController>();
            if (pc != null && pc.enabled) Active = this;
            if (rifle == null && !rifleLoading) _ = LoadRifleAsync();
        }

        public void Unbind()
        {
            CancelGrenadeAim();
            if (bakedRifleHidden) SetBakedRifleHidden(false);
            if (rifle != null) rifle.SetActive(false);
            if (heldGrenade != null) heldGrenade.SetActive(false);
            armR = armL = null;
            body = null; bodyMesh = null; fullTris = noRifleTris = null;
            mode = Mode.None; aimWeight = 0f;
            if (Active == this) Active = null;
        }

        private void OnDestroy()
        {
            if (Active == this) Active = null;
            if (rifle != null) Destroy(rifle);
            if (heldGrenade != null) Destroy(heldGrenade);
            if (arcLine != null) Destroy(arcLine.gameObject);
        }

        /// <summary>Vị trí/hướng cục bộ của xương lúc bind (so với xương cha) — tư thế tay buông như trên mesh gốc.</summary>
        private Quaternion BindLocalRotation(Matrix4x4[] bp, Transform[] bones, int i, out Vector3 localPos)
        {
            var bone = bones[i];
            localPos = bone.localPosition;
            int pi = System.Array.IndexOf(bones, bone.parent);
            if (pi < 0) return bone.localRotation;
            Matrix4x4 boneMesh = bp[i].inverse, parentMesh = bp[pi].inverse;
            Matrix4x4 local = parentMesh.inverse * boneMesh;
            return Quaternion.LookRotation(local.GetColumn(2), local.GetColumn(1));
        }

        /// <summary>
        /// Mô hình gốc gần như không gắn tay vào xương tay (tay dính theo thân). Gắn lại các đỉnh của hai cánh tay
        /// (danh sách vị trí đo trong Blender: Resources/Rig/hai_1972_arms.json) vào upper_arm; gần vai thì pha trộn
        /// với trọng số cũ để vai không bị rách.
        /// </summary>
        private bool RigArms(int iArmR, int iArmL)
        {
            if (bodyMesh == null) return false;
            var ta = Resources.Load<TextAsset>("Rig/hai_1972_arms");
            if (ta == null) return false;
            var data = JsonUtility.FromJson<ArmData>("{\"R\":" + ExtractArray(ta.text, "R") + ",\"L\":" + ExtractArray(ta.text, "L") + "}");
            if (data == null) return false;
            var map = new Dictionary<long, List<Vector4>>();   // ô lưới 1 mm → các điểm (x,y,z, bên*2+t)
            void Add(float[] arr, float side)
            {
                if (arr == null) return;
                for (int k = 0; k + 3 < arr.Length; k += 4)
                    {
                    long key = Cell(arr[k], arr[k + 1], arr[k + 2], 0, 0, 0);
                    if (!map.TryGetValue(key, out var list)) map[key] = list = new List<Vector4>(2);
                    list.Add(new Vector4(arr[k], arr[k + 1], arr[k + 2], side * 2f + arr[k + 3]));
                }
            }
            Add(data.R, 0f); Add(data.L, 1f);

            var verts = bodyMesh.vertices;
            var weights = bodyMesh.boneWeights;
            if (weights == null || weights.Length != verts.Length) return false;
            // 1) khớp vị trí từng đỉnh
            var hit = new bool[verts.Length];
            var sts = new Vector2[verts.Length];
            for (int i = 0; i < verts.Length; i++) hit[i] = Lookup(map, verts[i], out sts[i]);

            // 2) gom mảnh liền (theo tam giác) — mảnh khác (dây súng, hông) có đỉnh trùng chỗ bàn tay thì không được kéo theo tay
            var parent = new int[verts.Length];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;
            int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
            for (int sub = 0; sub < bodyMesh.subMeshCount; sub++)
            {
                var t = fullTris != null ? fullTris[sub] : bodyMesh.GetTriangles(sub);
                for (int k = 0; k + 2 < t.Length; k += 3)
                {
                    int a0 = Find(t[k]), a1 = Find(t[k + 1]), a2 = Find(t[k + 2]);
                    parent[a1] = a0; parent[Find(a2)] = a0;
                }
            }
            var total = new Dictionary<int, int>();
            var matched = new Dictionary<int, int>();
            for (int i = 0; i < verts.Length; i++)
            {
                int r = Find(i);
                total[r] = total.TryGetValue(r, out int c0) ? c0 + 1 : 1;
                if (hit[i]) matched[r] = matched.TryGetValue(r, out int c1) ? c1 + 1 : 1;
            }
            var sideOf = new Dictionary<int, float>();
            for (int i = 0; i < verts.Length; i++) if (hit[i]) sideOf[Find(i)] = sts[i].x;

            int n = 0;
            for (int i = 0; i < verts.Length; i++)
            {
                int r = Find(i);
                if (!matched.TryGetValue(r, out int m) || m < total[r] * 0.8f) continue;
                float side = hit[i] ? sts[i].x : sideOf[r];
                float tt = hit[i] ? sts[i].y : 0.5f;
                int bone = side < 0.5f ? iArmR : iArmL;
                float w = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.0f, 0.16f, tt));
                weights[i] = Blend(weights[i], bone, w);
                n++;
            }
            if (n == 0) return false;
            bodyMesh.boneWeights = weights;
            RiggedArmVertices = n;
            return true;
        }

        private static long Cell(float x, float y, float z, int dx, int dy, int dz)
        {
            long a = Mathf.FloorToInt(x * 1000f) + dx + 4000, b = Mathf.FloorToInt(y * 1000f) + dy + 4000, c = Mathf.FloorToInt(z * 1000f) + dz + 4000;
            return (a * 8192L + b) * 8192L + c;
        }

        /// <summary>Tìm điểm đo trong Blender trùng đỉnh này (sai số làm tròn &lt; 0,6 mm).</summary>
        private static bool Lookup(Dictionary<long, List<Vector4>> map, Vector3 v, out Vector2 st)
        {
            st = default;
            float best = 0.0006f * 0.0006f;
            bool found = false;
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        if (!map.TryGetValue(Cell(v.x, v.y, v.z, dx, dy, dz), out var list)) continue;
                        foreach (var p in list)
                        {
                            float d = (new Vector3(p.x, p.y, p.z) - v).sqrMagnitude;
                            if (d <= best) { best = d; found = true; st = new Vector2(p.w >= 2f ? 1f : 0f, p.w >= 2f ? p.w - 2f : p.w); }
                        }
                    }
            return found;
        }

        [System.Serializable] private class ArmData { public float[] R; public float[] L; }

        /// <summary>JSON là mảng lồng [[x,y,z,t],...]; JsonUtility không đọc được → làm phẳng thành [x,y,z,t,...].</summary>
        private static string ExtractArray(string json, string name)
        {
            int i = json.IndexOf("\"" + name + "\":", System.StringComparison.Ordinal);
            if (i < 0) return "[]";
            i = json.IndexOf('[', i);
            int depth = 0, j = i;
            for (; j < json.Length; j++)
            {
                if (json[j] == '[') depth++;
                else if (json[j] == ']') { depth--; if (depth == 0) break; }
            }
            string inner = json.Substring(i + 1, j - i - 1).Replace("[", "").Replace("]", "");
            return "[" + inner + "]";
        }


        private static BoneWeight Blend(BoneWeight o, int bone, float w)
        {
            var idx = new[] { o.boneIndex0, o.boneIndex1, o.boneIndex2, o.boneIndex3 };
            var ws = new[] { o.weight0 * (1f - w), o.weight1 * (1f - w), o.weight2 * (1f - w), o.weight3 * (1f - w) };
            int slot = -1;
            for (int k = 0; k < 4; k++) if (idx[k] == bone) { slot = k; break; }
            if (slot < 0)
            {
                slot = 0;
                for (int k = 1; k < 4; k++) if (ws[k] < ws[slot]) slot = k;
                ws[slot] = 0f;
                idx[slot] = bone;
            }
            ws[slot] += w;
            float sum = ws[0] + ws[1] + ws[2] + ws[3];
            if (sum <= 0f) { ws[slot] = 1f; sum = 1f; }
            // sắp xếp giảm dần như Unity yêu cầu
            for (int a = 0; a < 3; a++)
                for (int b = a + 1; b < 4; b++)
                    if (ws[b] > ws[a]) { (ws[a], ws[b]) = (ws[b], ws[a]); (idx[a], idx[b]) = (idx[b], idx[a]); }
            return new BoneWeight
            {
                boneIndex0 = idx[0], weight0 = ws[0] / sum,
                boneIndex1 = idx[1], weight1 = ws[1] / sum,
                boneIndex2 = idx[2], weight2 = ws[2] / sum,
                boneIndex3 = idx[3], weight3 = ws[3] / sum,
            };
        }

        /// <summary>
        /// Súng gắn sẵn trên mesh (treo dọc chân phải, mũi súng chúc xuống). Tách các tam giác nằm trong vùng súng
        /// để ẩn đi khi Hải cầm súng rời trên tay. Toạ độ hộp đo trong Blender rồi đổi sang hệ mesh Unity (-x, z, -y).
        /// </summary>
        private void PrepareBakedRifleHide()
        {
            if (body == null || body.sharedMesh == null || !body.sharedMesh.isReadable) return;
            // Mesh trong bộ đệm glTF dùng chung với bản sao khác → nhân bản riêng cho người chơi.
            bodyMesh = Instantiate(body.sharedMesh);
            bodyMesh.name = body.sharedMesh.name + "_Player";
            body.sharedMesh = bodyMesh;

            var boxes = new[]
            {
                new Bounds(), new Bounds(), new Bounds()
            };
            boxes[0].SetMinMax(new Vector3(0.02f, -0.80f, 0.15f), new Vector3(0.36f, 0.10f, 0.60f));   // thân súng
            boxes[1].SetMinMax(new Vector3(0.22f, -0.50f, -0.02f), new Vector3(0.45f, -0.24f, 0.50f)); // băng đạn
            boxes[2].SetMinMax(new Vector3(-0.03f, -0.98f, 0.25f), new Vector3(0.08f, -0.55f, 0.65f)); // lưỡi lê/mũi súng

            var verts = bodyMesh.vertices;
            var inside = new bool[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                var v = verts[i];
                inside[i] = boxes[0].Contains(v) || boxes[1].Contains(v) || boxes[2].Contains(v);
            }

            int subs = bodyMesh.subMeshCount;
            fullTris = new int[subs][];
            noRifleTris = new int[subs][];
            int hidden = 0;
            var keep = new List<int>();
            for (int s = 0; s < subs; s++)
            {
                var t = bodyMesh.GetTriangles(s);
                fullTris[s] = t;
                keep.Clear();
                for (int k = 0; k + 2 < t.Length; k += 3)
                {
                    if (inside[t[k]] && inside[t[k + 1]] && inside[t[k + 2]]) { hidden++; continue; }
                    keep.Add(t[k]); keep.Add(t[k + 1]); keep.Add(t[k + 2]);
                }
                noRifleTris[s] = keep.ToArray();
            }
            HiddenBakedTriangles = hidden;
            if (hidden == 0) { fullTris = noRifleTris = null; }
        }

        private void SetBakedRifleHidden(bool hide)
        {
            if (bakedRifleHidden == hide) return;
            bakedRifleHidden = hide;
            if (bodyMesh == null || fullTris == null) return;
            var src = hide ? noRifleTris : fullTris;
            for (int s = 0; s < src.Length; s++) bodyMesh.SetTriangles(src[s], s, false);
        }

        private async Task LoadRifleAsync()
        {
            rifleLoading = true;
            string path = Return72ModelPaths.Resolve("sungchinh.glb");
            if (!Return72ModelPaths.Exists(path)) { rifleLoading = false; return; }
            var holder = new GameObject("Hai_HeldRifle");
            var inner = new GameObject("model");
            inner.transform.SetParent(holder.transform, false);
            bool ok = await Return72RuntimeGltfCache.InstantiateIntoAsync(path, inner.transform);
            if (!ok || this == null)
            {
                Destroy(holder);
                rifleLoading = false;
                return;
            }
            // Đưa điểm ốp cầm (tay phải nắm) về gốc của holder để đặt súng theo vị trí bàn tay.
            inner.transform.localPosition = -RifleGripLocal;
            foreach (var c in holder.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var r in holder.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            holder.SetActive(false);
            rifle = holder;
            rifleLoading = false;
        }

        // ---------------------------------------------------------------- lệnh từ chiến đấu / HUD
        /// <summary>Gọi mỗi khi người chơi bắn: giơ súng lên (nếu chưa), quay người theo hướng ngắm, giật súng.</summary>
        public void OnRifleFired(Vector3 dir)
        {
            if (!IsBound) return;
            if (mode == Mode.GrenadeAim) CancelGrenadeAim();
            if (mode == Mode.Throwing) return;
            mode = Mode.Rifle;
            dir.y = Mathf.Clamp(dir.y, -0.25f, 0.35f);
            if (dir.sqrMagnitude > 0.001f) aimDir = dir.normalized;
            aimWeight = Mathf.Max(aimWeight, 0.75f);   // giơ súng gần như ngay lập tức
            holdTimer = 2.6f;
            kick = 1f;
            FaceFlat(aimDir, 1f);
            SpawnMuzzleFlash();
        }

        /// <summary>Đầu nòng khi đã giơ súng (dùng cho vệt đạn). Trả về false nếu chưa có mô hình.</summary>
        public bool TryGetMuzzle(Vector3 dir, out Vector3 muzzle)
        {
            muzzle = Vector3.zero;
            if (!IsBound) return false;
            ComputeRiflePose(dir.sqrMagnitude > 0.001f ? dir.normalized : transform.forward, 0f, out _, out _, out Vector3 grip, out Quaternion rot);
            if (RebuiltModel) grip = RebuiltGrip(dir.sqrMagnitude > 0.001f ? dir.normalized : transform.forward, 0f, out _);
            muzzle = grip + rot * (RifleMuzzleLocal - RifleGripLocal) * RifleScale();
            return true;
        }

        public bool BeginGrenadeAim()
        {
            if (!IsBound || mode == Mode.Throwing) return false;
            if (SaveService.Instance == null || SaveService.Instance.Data.grenadeCount <= 0)
            {
                MobileCombatSkillHUD.Instance?.ShowSubtleNotice("Đã hết lựu đạn!");
                return false;
            }
            mode = Mode.GrenadeAim;
            rangeOffset = 0f;
            EnsureGrenadeVisuals();
            heldGrenade.SetActive(true);
            UpdateGrenadeTarget();
            return true;
        }

        public void CancelGrenadeAim()
        {
            if (mode != Mode.GrenadeAim) return;
            mode = Mode.None;
            debugTargetHold = false;
            if (heldGrenade != null) heldGrenade.SetActive(false);
            ShowGrenadeGuides(false);
        }

        /// <summary>Ném vào điểm đang ngắm. Trả về false nếu không đang ngắm hoặc hết lựu đạn.</summary>
        public bool ThrowAimedGrenade()
        {
            if (mode != Mode.GrenadeAim) return false;
            var stats = GetComponent<PlayerSurvivalStats>();
            if (stats == null || !stats.TryConsumeGrenade())
            {
                CancelGrenadeAim();
                MobileCombatSkillHUD.Instance?.ShowSubtleNotice("Đã hết lựu đạn!");
                return false;
            }
            UpdateGrenadeTarget();
            ShowGrenadeGuides(false);
            mode = Mode.Throwing;
            throwT = 0f;
            releasedThisThrow = false;
            return true;
        }

        /// <summary>Playtest: đặt thẳng điểm ngắm (bỏ qua máy quay).</summary>
        public void DebugSetGrenadeTarget(Vector3 p)
        {
            grenadeTarget = GroundAt(p);
            debugTargetHold = true;
        }
        private bool debugTargetHold;

        // ---------------------------------------------------------------- mỗi khung hình
        private void Update()
        {
            if (!IsBound) return;
            if (Active != this)
            {
                var pc = GetComponent<PlayerController>();
                if (pc != null && pc.enabled) Active = this;
            }
            bool war = GameManager.Instance == null || GameManager.Instance.CurrentEra == TimelineEra.War1972;
            bool playing = GameManager.Instance == null || GameManager.Instance.State == GameState.Playing;
            if (!war) { CancelGrenadeAim(); mode = Mode.None; }
            if (!playing) return;

            if (mode == Mode.GrenadeAim)
            {
                var mouse = UnityEngine.InputSystem.Mouse.current;
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (mouse != null) rangeOffset = Mathf.Clamp(rangeOffset + mouse.scroll.ReadValue().y * 0.012f, -12f, 12f);
                if ((mouse != null && mouse.rightButton.wasPressedThisFrame) || (kb != null && kb.escapeKey.wasPressedThisFrame))
                {
                    if (kb != null && kb.escapeKey.wasPressedThisFrame) escFrame = Time.frameCount;
                    CancelGrenadeAim();
                }
                else if (mouse != null && mouse.leftButton.wasPressedThisFrame && !MouseOverHud(mouse.position.ReadValue()))
                {
                    ThrowAimedGrenade();
                }
                if (mode == Mode.GrenadeAim) UpdateGrenadeTarget();
            }
        }

        private static bool MouseOverHud(Vector2 pos)
        {
            // Thanh trên cùng (Hỏi Saly, Kỷ vật…) và cụm nút cảm ứng góc phải dưới.
            return pos.y > Screen.height - 80f || (pos.x > Screen.width - 330f && pos.y < 330f && MobileCombatSkillHUD.TouchUiActive);
        }

        private void LateUpdate()
        {
            if (!IsBound) return;
            if (ArmsRigged)
            {
                // Tay buông theo thân như mesh gốc (hoạt ảnh vung tay của xương không khớp với mesh này).
                armR.localPosition = restPosR; armR.localRotation = restRotR;
                armL.localPosition = restPosL; armL.localRotation = restRotL;
            }
            float dt = Time.deltaTime;
            if (dt <= 0f && mode != Mode.GrenadeAim) return;

            if (mode == Mode.Rifle)
            {
                holdTimer -= dt;
                aimWeight = Mathf.MoveTowards(aimWeight, 1f, dt * 8f);
                if (holdTimer <= 0f) mode = Mode.None;
                Vector3 camFwd = CamForward();
                if (camFwd.sqrMagnitude > 0.01f) aimDir = Vector3.Slerp(aimDir, camFwd, dt * 6f);
                FaceFlat(aimDir, dt * 14f);
            }
            else if (mode == Mode.None)
            {
                aimWeight = Mathf.MoveTowards(aimWeight, 0f, dt * 4f);
            }
            kick = Mathf.MoveTowards(kick, 0f, dt * 9f);

            bool showHeldRifle = rifle != null && (mode == Mode.Rifle || (mode == Mode.None && aimWeight > 0.05f));
            // Khi giơ tay ném lựu đạn, phần súng dính trên mesh cũng phải ẩn (một phần súng nằm trong vùng bàn tay).
            SetBakedRifleHidden(showHeldRifle || mode == Mode.GrenadeAim || mode == Mode.Throwing);
            if (rifle != null && rifle.activeSelf != showHeldRifle) rifle.SetActive(showHeldRifle);

            if (showHeldRifle || (mode == Mode.None && aimWeight > 0f))
            {
                ApplyRiflePose(aimWeight);
            }

            if (mode == Mode.GrenadeAim) ApplyGrenadeHoldPose(dt);
            else if (mode == Mode.Throwing) ApplyThrowPose(dt);
        }

        private Vector3 CamForward()
        {
            // Chỉ theo máy quay góc ba khi nó đang điều khiển (playtest có thể tạm đặt máy quay chỗ khác).
            var tpc = ThirdPersonCamera.Instance;
            var cam = Camera.main;
            if (tpc == null || !tpc.isActiveAndEnabled || cam == null) return Vector3.zero;
            return cam.transform.forward;
        }

        private void FaceFlat(Vector3 dir, float t)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;
            var target = Quaternion.LookRotation(dir.normalized, Vector3.up);
            transform.rotation = t >= 1f ? target : Quaternion.Slerp(transform.rotation, target, Mathf.Clamp01(t));
        }

        private static float RifleScale() => RifleLengthMeters / 0.913f;

        // ---------------------------------------------------------------- tư thế súng
        /// <summary>
        /// Tính hướng hai cánh tay (tay cứng) và vị trí/hướng súng. Tay phải chĩa xuống-ra trước tới ốp cầm,
        /// súng nằm theo hướng ngắm, tay trái vươn tới ốp lót tay phía trước trên cùng trục nòng.
        /// </summary>
        private void ComputeRiflePose(Vector3 dir, float recoil, out Vector3 dirR, out Vector3 dirL, out Vector3 grip, out Quaternion rot)
        {
            Vector3 up = Vector3.up;
            Vector3 fwd = dir;
            Vector3 flat = new Vector3(fwd.x, 0f, fwd.z);
            if (flat.sqrMagnitude < 0.0001f) flat = transform.forward;
            flat.Normalize();
            Vector3 right = Vector3.Cross(up, flat).normalized;

            Vector3 sR = armR.TransformPoint(shoulderLocalR), sL = armL.TransformPoint(shoulderLocalL);
            float lenR = armR.TransformVector(handLocalR - shoulderLocalR).magnitude;
            float lenL = armL.TransformVector(handLocalL - shoulderLocalL).magnitude;

            // Tay phải: xuống ~30°, hơi khép vào trong; nghiêng theo góc ngắm lên/xuống.
            float pitch = Mathf.Asin(Mathf.Clamp(fwd.y, -0.6f, 0.6f));
            float armDown = Mathf.Deg2Rad * 20f - pitch * 0.8f - recoil * Mathf.Deg2Rad * 7f;
            dirR = (flat * Mathf.Cos(armDown) - up * Mathf.Sin(armDown) - right * 0.16f).normalized;
            grip = sR + dirR * lenR;

            // Nòng súng: theo hướng ngắm, giật ngóc lên khi bắn.
            Vector3 barrel = Quaternion.AngleAxis(-recoil * 6f, right) * fwd;
            barrel.Normalize();
            grip -= barrel * recoil * 0.04f;

            // Tay trái tới điểm trên trục nòng cách tay phải d (giải |grip + barrel·d − sL| = lenL).
            Vector3 w = grip - sL;
            float b = Vector3.Dot(barrel, w);
            float disc = b * b - w.sqrMagnitude + lenL * lenL;
            float d = disc > 0f ? -b + Mathf.Sqrt(disc) : 0.28f;
            d = Mathf.Clamp(d, 0.18f, 0.42f);
            Vector3 handL = grip + barrel * d - up * 0.03f;
            dirL = (handL - sL).normalized;

            // Súng: trục cục bộ -X là nòng, +Y là phía trên. Dùng LookRotation cho +Z rồi xoay -90° quanh Y để -X trùng nòng.
            rot = Quaternion.LookRotation(barrel, up) * Quaternion.Euler(0f, 90f, 0f);
        }

        private void ApplyRiflePose(float w)
        {
            if (w <= 0.001f) return;
            Vector3 dir = mode == Mode.Rifle ? aimDir : (aimDir.sqrMagnitude > 0.01f ? aimDir : transform.forward);
            ComputeRiflePose(dir, kick, out Vector3 dirR, out Vector3 dirL, out _, out Quaternion rot);
            if (RebuiltModel) { ApplyRiflePoseIK(dir, rot, w); return; }
            PointArm(armR, shoulderLocalR, handLocalR, dirR, w);
            PointArm(armL, shoulderLocalL, handLocalL, dirL, w);

            if (rifle != null && rifle.activeSelf)
            {
                // Đặt súng vào bàn tay phải thật sau khi đã xoay tay.
                Vector3 handR = armR.TransformPoint(handLocalR);
                Vector3 along = (handR - armR.TransformPoint(shoulderLocalR)).normalized;
                rifle.transform.position = handR + along * 0.03f;
                rifle.transform.rotation = rot;
                rifle.transform.localScale = Vector3.one * RifleScale();
            }
        }

        /// <summary>Điểm ốp cầm khi ngắm (bản dựng lại): thấp hơn vai 16 cm, ra trước 24 cm, khép vào giữa 6 cm; lùi theo giật.</summary>
        private Vector3 RebuiltGrip(Vector3 dir, float recoil, out Vector3 barrel)
        {
            Vector3 flat = new Vector3(dir.x, 0f, dir.z);
            if (flat.sqrMagnitude < 0.0001f) flat = transform.forward;
            flat.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, flat).normalized;
            barrel = (Quaternion.AngleAxis(-recoil * 6f, right) * dir).normalized;
            return ShoulderPos(true) - Vector3.up * 0.16f + barrel * 0.24f - right * 0.06f - barrel * recoil * 0.04f;
        }

        /// <summary>Bản dựng lại: báng tì vai, tay phải cầm ốp cầm trước ngực (khuỷu gập), tay trái đỡ ốp lót tay.</summary>
        private void ApplyRiflePoseIK(Vector3 dir, Quaternion rot, float w)
        {
            Vector3 grip = RebuiltGrip(dir, kick, out Vector3 barrel);
            Vector3 fore = grip + barrel * 0.30f - Vector3.up * 0.03f;
            ReachArm(true, grip, w);
            ReachArm(false, fore, w);
            if (rifle != null && rifle.activeSelf)
            {
                float sc = RifleScale();
                rifle.transform.rotation = rot;
                rifle.transform.localScale = Vector3.one * sc;
                rifle.transform.position = Vector3.Lerp(PalmPos(true), grip, 0.5f) - rot * (RifleGripLocal * sc);
            }
        }

        /// <summary>Xoay cả cánh tay (cứng) quanh khớp vai thật để hướng vai→bàn tay trùng desiredDir.</summary>
        private static void PointArm(Transform arm, Vector3 shoulderLocal, Vector3 handLocal, Vector3 desiredDir, float w)
        {
            Vector3 pivot = arm.TransformPoint(shoulderLocal);
            Vector3 cur = arm.TransformPoint(handLocal) - pivot;
            if (cur.sqrMagnitude < 1e-6f || w <= 0f) return;
            Quaternion q = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(cur, desiredDir), Mathf.Clamp01(w));
            arm.position = pivot + q * (arm.position - pivot);
            arm.rotation = q * arm.rotation;
        }

        // ---------------------------------------------------------------- tay có khuỷu (bản dựng lại)
        private Vector3 ShoulderPos(bool right) => RebuiltModel ? (right ? armR : armL).position
            : (right ? armR.TransformPoint(shoulderLocalR) : armL.TransformPoint(shoulderLocalL));

        /// <summary>Lòng bàn tay (chỗ cầm súng / lựu đạn).</summary>
        private Vector3 PalmPos(bool right)
        {
            if (!RebuiltModel) return right ? armR.TransformPoint(handLocalR) : armL.TransformPoint(handLocalL);
            var h = right ? handBoneR : handBoneL; var f = right ? foreR : foreL;
            return h.position + (h.position - f.position).normalized * 0.06f;
        }

        private Vector3 ArmAlong(bool right)
        {
            if (!RebuiltModel) return (PalmPos(right) - ShoulderPos(right)).normalized;
            var h = right ? handBoneR : handBoneL; var f = right ? foreR : foreL;
            return (h.position - f.position).normalized;
        }

        private float ArmReach(bool right)
        {
            if (!RebuiltModel) return right ? armR.TransformVector(handLocalR - shoulderLocalR).magnitude : armL.TransformVector(handLocalL - shoulderLocalL).magnitude;
            var a = right ? armR : armL; var f = right ? foreR : foreL; var h = right ? handBoneR : handBoneL;
            return (f.position - a.position).magnitude + (h.position - f.position).magnitude + 0.06f;
        }

        /// <summary>Hướng tay theo dir: mô hình cũ xoay cả tay cứng; bản dựng lại đưa bàn tay tới điểm cách vai reach·dài tay, khuỷu gập tự nhiên.</summary>
        private void AimArm(bool right, Vector3 dir, float w, float reach = 0.88f)
        {
            if (!RebuiltModel)
            {
                if (right) PointArm(armR, shoulderLocalR, handLocalR, dir, w);
                else PointArm(armL, shoulderLocalL, handLocalL, dir, w);
                return;
            }
            ReachArm(right, ShoulderPos(right) + dir.normalized * ArmReach(right) * reach, w);
        }

        /// <summary>IK hai đoạn: đưa lòng bàn tay tới palmTarget (trộn theo w), khuỷu hướng xuống và ra ngoài.</summary>
        private void ReachArm(bool right, Vector3 palmTarget, float w)
        {
            if (w <= 0.001f) return;
            Transform upper = right ? armR : armL, fore = right ? foreR : foreL, hand = right ? handBoneR : handBoneL;
            Vector3 a = upper.position, b = fore.position, c = hand.position;
            float la = (b - a).magnitude, lb = (c - b).magnitude;
            if (la < 1e-4f || lb < 1e-4f) return;
            // lòng bàn tay nằm trước cổ tay 6 cm theo hướng cẳng tay → mục tiêu cho cổ tay
            Vector3 palmNow = PalmPos(right);
            Vector3 palm = Vector3.Lerp(palmNow, palmTarget, Mathf.Clamp01(w));
            Vector3 toPalm = palm - a;
            Vector3 t = palm - toPalm.normalized * 0.06f;
            Vector3 d = t - a;
            float dist = Mathf.Clamp(d.magnitude, Mathf.Abs(la - lb) + 0.01f, la + lb - 0.005f);
            Vector3 dir = d.normalized;
            Vector3 side = transform.right * (right ? 1f : -1f);
            Vector3 pole = -Vector3.up * 0.8f + side * 0.55f - transform.forward * 0.2f;
            Vector3 m = pole - dir * Vector3.Dot(pole, dir);
            if (m.sqrMagnitude < 1e-6f) m = -transform.forward;
            m.Normalize();
            float cosA = Mathf.Clamp((la * la + dist * dist - lb * lb) / (2f * la * dist), -1f, 1f);
            Vector3 elbow = a + dir * (la * cosA) + m * (la * Mathf.Sqrt(1f - cosA * cosA));
            upper.rotation = Quaternion.FromToRotation(b - a, elbow - a) * upper.rotation;
            b = fore.position; c = hand.position;
            Vector3 wrist = a + dir * dist;
            fore.rotation = Quaternion.FromToRotation(c - b, wrist - b) * fore.rotation;
            if (right) ElbowBendDeg = 180f - Vector3.Angle(a - fore.position, hand.position - fore.position);
        }

        private void SpawnMuzzleFlash()
        {
            if (!TryGetMuzzle(aimDir, out Vector3 m)) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "MuzzleFlash";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = m + aimDir * 0.06f;
            go.transform.rotation = Quaternion.LookRotation(aimDir);
            go.transform.localScale = new Vector3(0.11f, 0.11f, 0.30f);
            go.GetComponent<MeshRenderer>().sharedMaterial = Return72MobileGraphics.CreateUnlitTransparentMaterial("M_MuzzleFlash", new Color(1f, 0.78f, 0.32f, 0.95f));
            var lightGo = new GameObject("MuzzleLight");
            lightGo.transform.SetParent(go.transform, false);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point; l.range = 4.5f; l.intensity = 2.6f; l.color = new Color(1f, 0.72f, 0.35f);
            Destroy(go, 0.06f);
        }

        // ---------------------------------------------------------------- lựu đạn
        private void EnsureGrenadeVisuals()
        {
            if (heldGrenade == null)
            {
                heldGrenade = BuildStickGrenade();
                heldGrenade.SetActive(false);
            }
            if (arcLine == null)
            {
                var root = new GameObject("GrenadeAimGuides");
                arcLine = NewLine(root.transform, "Arc", 32, 0.05f, new Color(1f, 0.86f, 0.45f, 0.9f));
                ringInner = NewLine(root.transform, "Target", 33, 0.14f, new Color(1f, 0.42f, 0.16f, 0.95f));
                ringBlast = NewLine(root.transform, "Blast", 49, 0.09f, new Color(1f, 0.55f, 0.25f, 0.55f));
                targetDisc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                targetDisc.name = "TargetDisc";
                Destroy(targetDisc.GetComponent<Collider>());
                targetDisc.transform.SetParent(root.transform, false);
                targetDisc.GetComponent<Renderer>().sharedMaterial = Return72MobileGraphics.CreateUnlitTransparentMaterial("M_GrenadeDisc", new Color(1f, 0.38f, 0.12f, 0.38f));
                targetDisc.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ringInner.loop = ringBlast.loop = true;
            }
            ShowGrenadeGuides(true);
        }

        private static LineRenderer NewLine(Transform parent, string name, int n, float width, Color c)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = n;
            lr.useWorldSpace = true;
            lr.startWidth = lr.endWidth = width;
            lr.material = Return72MobileGraphics.CreateUnlitTransparentMaterial("M_GrenadeGuide_" + name, c);
            lr.startColor = lr.endColor = c;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            return lr;
        }

        private void ShowGrenadeGuides(bool on)
        {
            if (arcLine != null) arcLine.transform.parent.gameObject.SetActive(on);
        }

        /// <summary>Lựu đạn gang khía 3D (luudan_1972.glb dựng bằng Blender 5.2 PBR) có fallback khối cơ bản tức thời khi đang nạp cache.</summary>
        private static GameObject BuildStickGrenade()
        {
            var root = new GameObject("Grenade1972_3D");
            var fb = new GameObject("FallbackVisual");
            fb.transform.SetParent(root.transform, false);
            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.transform.SetParent(fb.transform, false);
            head.transform.localScale = new Vector3(0.085f, 0.115f, 0.085f);
            head.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            head.GetComponent<Renderer>().sharedMaterial = Return72MobileGraphics.CreateUnlitTransparentMaterial("M_GrenadeHead", new Color(0.22f, 0.27f, 0.17f, 1f));
            foreach (var c in fb.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            AttachRealGrenadeMeshAsync(root.transform, fb);
            return root;
        }

        private static async void AttachRealGrenadeMeshAsync(Transform holder, GameObject fallbackGo)
        {
            string glbPath = Return72ModelPaths.Resolve("luudan_1972.glb");
            if (!Return72ModelPaths.Exists(glbPath) || holder == null) return;
            var meshGo = new GameObject("Mesh_LuuDan1972");
            meshGo.transform.SetParent(holder, false);
            bool ok = await Return72RuntimeGltfCache.InstantiateIntoAsync(glbPath, meshGo.transform);
            if (!ok || holder == null || meshGo == null) return;
            var renderers = meshGo.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                float maxD = Mathf.Max(b.size.x, b.size.y, b.size.z);
                if (maxD > 0.005f) meshGo.transform.localScale = Vector3.one * (0.16f / maxD);
            }
            if (fallbackGo != null) Object.Destroy(fallbackGo);
        }

        private Vector3 ThrowOrigin()
        {
            return armR != null ? ShoulderPos(true) + Vector3.up * 0.45f : transform.position + Vector3.up * 2f;
        }

        private void UpdateGrenadeTarget()
        {
            if (debugTargetHold)
            {
                Vector3 f = grenadeTarget - transform.position; f.y = 0f;
                FaceFlat(f, 1f);
                DrawGuides();
                return;
            }
            var cam = Camera.main;
            Vector3 origin = transform.position;
            Vector3 fwd = cam != null ? cam.transform.forward : transform.forward;
            Vector3 flat = new Vector3(fwd.x, 0f, fwd.z);
            if (flat.sqrMagnitude < 0.0001f) flat = transform.forward;
            flat.Normalize();

            float dist = GrenadeMaxRange * 0.6f;
            if (cam != null && Physics.Raycast(cam.transform.position, fwd, out RaycastHit hit, 80f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<PlayerController>() == null)
            {
                Vector3 d = hit.point - origin; d.y = 0f;
                dist = d.magnitude;
            }
            else if (fwd.y > -0.02f)
            {
                dist = GrenadeMaxRange;
            }
            dist = Mathf.Clamp(dist + rangeOffset, GrenadeMinRange, GrenadeMaxRange);

            Vector3 p = origin + flat * dist;
            grenadeTarget = GroundAt(p);
            FaceFlat(flat, Time.unscaledDeltaTime * 12f);
            DrawGuides();
        }

        private static Vector3 GroundAt(Vector3 p)
        {
            // Dò từ ngang ngực xuống: lấy mặt đất/ụ gần nhất bên dưới (bỏ qua mái/vòm, người, lính).
            var hits = Physics.RaycastAll(p + Vector3.up * 2.2f, Vector3.down, 12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.PositiveInfinity;
            Vector3 res = p;
            foreach (var h in hits)
            {
                if (h.collider.GetComponentInParent<PlayerController>() != null) continue;
                if (h.collider.GetComponentInParent<RETURN72.Gameplay.CombatUnit1972>() != null) continue;
                if (h.distance < best) { best = h.distance; res = h.point; }
            }
            return res;
        }

        /// <summary>Đường bay parabol từ tay tới điểm ngắm; cắt ở chỗ va vào tường (đó mới là điểm rơi thật).</summary>
        private List<Vector3> ComputeArc(Vector3 from, Vector3 to, out float flightTime, out Vector3 landing)
        {
            const float g = 9.81f;
            float horiz = new Vector2(to.x - from.x, to.z - from.z).magnitude;
            float apex = Mathf.Max(from.y, to.y) + Mathf.Clamp(horiz * 0.16f, 0.8f, 3.2f);
            float vy = Mathf.Sqrt(2f * g * Mathf.Max(0.05f, apex - from.y));
            float tUp = vy / g;
            float tDown = Mathf.Sqrt(2f * Mathf.Max(0.05f, apex - to.y) / g);
            flightTime = tUp + tDown;
            Vector3 vxz = new Vector3(to.x - from.x, 0f, to.z - from.z) / flightTime;
            var pts = new List<Vector3>(arcLine != null ? arcLine.positionCount : 32);
            int n = 31;
            landing = to;
            Vector3 prev = from;
            pts.Add(from);
            for (int i = 1; i <= n; i++)
            {
                float t = flightTime * i / n;
                Vector3 p = from + vxz * t + Vector3.up * (vy * t - 0.5f * g * t * t);
                if (Physics.Linecast(prev, p, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && hit.collider.GetComponentInParent<PlayerController>() == null
                    && hit.collider.GetComponentInParent<RETURN72.Gameplay.CombatUnit1972>() == null)
                {
                    landing = hit.point;
                    flightTime = Mathf.Lerp(flightTime * (i - 1) / n, t, Mathf.Clamp01(hit.distance / Mathf.Max(0.001f, (p - prev).magnitude)));
                    pts.Add(hit.point);
                    return pts;
                }
                pts.Add(p);
                prev = p;
            }
            return pts;
        }

        private void DrawGuides()
        {
            if (arcLine == null) return;
            var pts = ComputeArc(ThrowOrigin(), grenadeTarget, out _, out Vector3 landing);
            arcLine.positionCount = pts.Count;
            for (int i = 0; i < pts.Count; i++) arcLine.SetPosition(i, pts[i]);
            DrawRing(ringInner, landing, 0.9f);
            if (targetDisc != null)
            {
                targetDisc.transform.position = landing + Vector3.up * 0.16f;
                targetDisc.transform.localScale = new Vector3(1.8f, 0.01f, 1.8f);
            }
            DrawRing(ringBlast, landing, GrenadeBlastRadius * 0.62f);
        }

        private static void DrawRing(LineRenderer lr, Vector3 c, float r)
        {
            int n = lr.positionCount;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                lr.SetPosition(i, GroundAt(c + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r)) + Vector3.up * 0.18f);
            }
        }

        private void ApplyGrenadeHoldPose(float dt)
        {
            // Tay phải giơ ra sau-lên cầm lựu đạn, tay trái chỉ về phía điểm ném.
            Vector3 flat = grenadeTarget - transform.position; flat.y = 0f;
            if (flat.sqrMagnitude < 0.01f) flat = transform.forward;
            flat.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, flat).normalized;
            Vector3 dirR = (Vector3.up * 0.72f - flat * 0.55f + right * 0.30f).normalized;
            Vector3 dirL = (flat * 0.85f + Vector3.up * 0.25f - right * 0.15f).normalized;
            AimArm(true, dirR, 1f, 0.8f);
            AimArm(false, dirL, 0.9f, 0.92f);
            PlaceHeldGrenade();
        }

        private void ApplyThrowPose(float dt)
        {
            throwT += dt;
            const float dur = 0.42f, releaseAt = 0.17f;
            Vector3 flat = grenadeTarget - transform.position; flat.y = 0f;
            if (flat.sqrMagnitude < 0.01f) flat = transform.forward;
            flat.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, flat).normalized;
            Vector3 cocked = (Vector3.up * 0.72f - flat * 0.55f + right * 0.30f).normalized;
            Vector3 over = (Vector3.up * 0.75f + flat * 0.62f + right * 0.08f).normalized;
            Vector3 follow = (flat * 0.75f - Vector3.up * 0.55f - right * 0.12f).normalized;
            float u = Mathf.Clamp01(throwT / dur);
            Vector3 dirR = u < 0.45f ? Vector3.Slerp(cocked, over, u / 0.45f) : Vector3.Slerp(over, follow, (u - 0.45f) / 0.55f);
            float wOut = throwT > dur ? Mathf.Clamp01(1f - (throwT - dur) / 0.25f) : 1f;
            AimArm(true, dirR, wOut, u < 0.45f ? 0.8f : 0.95f);
            AimArm(false, (flat * 0.6f - Vector3.up * 0.6f - right * 0.2f).normalized, wOut * 0.6f);

            if (!releasedThisThrow)
            {
                PlaceHeldGrenade();
                if (throwT >= releaseAt)
                {
                    releasedThisThrow = true;
                    Vector3 start = heldGrenade != null ? heldGrenade.transform.position : ThrowOrigin();
                    if (heldGrenade != null) heldGrenade.SetActive(false);
                    StartCoroutine(FlyGrenade(start, grenadeTarget));
                }
            }
            if (throwT > dur + 0.25f) { mode = Mode.None; debugTargetHold = false; }
        }

        private void PlaceHeldGrenade()
        {
            if (heldGrenade == null) return;
            if (!heldGrenade.activeSelf) heldGrenade.SetActive(true);
            Vector3 hand = PalmPos(true);
            Vector3 along = ArmAlong(true);
            heldGrenade.transform.position = hand + along * (RebuiltModel ? 0.0f : 0.05f);
            heldGrenade.transform.rotation = Quaternion.LookRotation(transform.forward, along);
        }

        private IEnumerator FlyGrenade(Vector3 from, Vector3 target)
        {
            var g = BuildStickGrenade();
            g.name = "ThrownGrenade";
            var pts = ComputeArc(from, target, out float flight, out Vector3 landing);
            float total = Mathf.Max(0.2f, flight);
            // phân bổ thời gian đều theo số điểm
            float t = 0f;
            int segs = Mathf.Max(1, pts.Count - 1);
            while (t < total && g != null)
            {
                t += Time.deltaTime;
                float f = Mathf.Clamp01(t / total) * segs;
                int i = Mathf.Min(segs - 1, Mathf.FloorToInt(f));
                g.transform.position = Vector3.Lerp(pts[i], pts[i + 1], f - i);
                g.transform.Rotate(Vector3.right, 720f * Time.deltaTime, Space.Self);
                yield return null;
            }
            if (g != null) g.transform.position = landing + Vector3.up * 0.06f;
            float fuse = 0.55f;
            while (fuse > 0f) { fuse -= Time.deltaTime; yield return null; }
            if (g != null) Destroy(g);
            GrenadesExploded++;
            RETURN72.Gameplay.BattlefieldCombat1972.ExplodePlayerGrenadeAt(landing, transform);
        }

        // ---------------------------------------------------------------- gợi ý thao tác
        private void OnGUI()
        {
            if (mode != Mode.GrenadeAim) return;
            if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing) return;
            bool touch = MobileCombatSkillHUD.TouchUiActive;
            string msg = touch
                ? "NGẮM LỰU ĐẠN · kéo để xoay máy quay chọn chỗ ném · bấm LỰU lần nữa để ném · HỦY để thôi"
                : "NGẮM LỰU ĐẠN · xoay máy quay / lăn chuột để chọn chỗ ném · G hoặc chuột trái: ném · chuột phải/Esc: hủy";
            float s = Mathf.Max(0.6f, Screen.height / 720f);
            var st = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(15 * s), wordWrap = true };
            st.normal.textColor = new Color(1f, 0.9f, 0.62f);
            float w = Mathf.Min(Screen.width - 40f, 900f * s), h = 34f * s;
            var r = new Rect((Screen.width - w) * 0.5f, Screen.height * 0.16f, w, h);
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(r, msg, st);
        }
    }
}
