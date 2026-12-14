using RETURN72.Core;
using RETURN72.Gameplay;
using RETURN72.Player;
using UnityEngine;

namespace RETURN72.Narrative
{
    /// <summary>
    /// Một trong 5 Điểm Ký Ức (MP-01 đến MP-05) trong Thành cổ Quảng Trị:
    /// - MP-01 Cửa Đông (Gateway, mở Hồi 1)
    /// - MP-02 Hầm Dinh Tỉnh Trưởng (Gateway, mở Hồi 2, gắn nhãn RECONSTRUCTION)
    /// - MP-03 Bến Vượt sông Thạch Hãn (Echo, tự động đưa Hải trở về hiện tại sau 60–90 giây)
    /// - MP-04 Góc Đông Bắc (Gateway, mở Hồi 3 ở hiện tại)
    /// - MP-05 Cửa Tây (Closure, khép lại Hồi 4 — Hải hy sinh ngoài màn hình)
    /// </summary>
    [DisallowMultipleComponent]
    public class MemoryPoint : MonoBehaviour
    {
        [SerializeField] private string pointCode = "MP-01";
        [SerializeField] private string title = "Cửa Đông";
        [SerializeField] private MemoryPointKind kind = MemoryPointKind.Gateway;
        [SerializeField] private int targetAct = 1;
        [SerializeField] private string cutsceneId = "Act1_CuaDong";
        [SerializeField] private bool isReconstruction = false;
        [SerializeField] private float echoReturnSeconds = 65f;

        public static float ActiveEchoSecondsRemaining { get; private set; } = -1f;

        private Transform labelVisual;
        private bool labelSpawned;
        private bool echoCountdownActive;
        private float echoRemaining;

        public void Configure(string code, string nameLabel, MemoryPointKind mpKind, int act, string cutscene, bool reconstruction, float echoSec = 65f)
        {
            pointCode = code;
            title = nameLabel;
            kind = mpKind;
            targetAct = act;
            cutsceneId = cutscene;
            isReconstruction = reconstruction;
            echoReturnSeconds = Mathf.Clamp(echoSec, 60f, 90f);
            SetupVisualAndInteractable();
        }

        private void Start()
        {
            if (!labelSpawned)
            {
                SetupVisualAndInteractable();
            }
        }

        private void SetupVisualAndInteractable()
        {
            var inter = GetComponent<Interactable>();
            if (inter == null) inter = gameObject.AddComponent<Interactable>();
            inter.InteractableId = pointCode;
            inter.ActionVerb = $"Kết nối ký ức {pointCode}: {title}";
            inter.MaxDistance = 2.5f;
            inter.Availability = EraAvailability.BothEras;
            inter.Interacted -= OnMemoryPointActivated;
            inter.Interacted += OnMemoryPointActivated;

            // Checklist H2-13: MP-02 mở bằng cách chạm bi đông móp đặt trong hầm, kích hoạt vô điều kiện
            // (không cần đã nhặt bi đông ở Hồi 1).
            if (pointCode == "MP-02")
            {
                inter.ActionVerb = "Chạm bi đông móp — mở ký ức Hầm Dinh Tỉnh Trưởng";
                SpawnTouchObjectAsync("binhnuoc.glb", 0.32f);
            }

            // Không hiển thị chòm sáng / trụ sáng phát quang (MP_Ring / MP_Pillar);
            // người chơi đi theo chỉ dẫn mục tiêu & la bàn đến điểm cuối một cách chân thực.
            if (!labelSpawned)
            {
                labelSpawned = true;
                // Biển chữ 3D tôn nghiêm (kèm nhãn RECONSTRUCTION bắt buộc nếu là công trình tái dựng như MP-02)
                var labelGo = new GameObject($"MP_Label_{pointCode}");
                labelGo.transform.SetParent(transform, false);
                labelGo.transform.localPosition = new Vector3(0f, 1.95f, 0f);
                var tm = labelGo.AddComponent<TextMesh>();
                Font f = RETURN72.UI.Return72Fonts.Vietnamese(48);
                if (f != null)
                {
                    tm.font = f;
                    var tmr = labelGo.GetComponent<MeshRenderer>();
                    if (tmr != null && f.material != null) tmr.sharedMaterial = f.material;
                }
                tm.text = isReconstruction
                    ? $"{pointCode} — {title}\n[TÁI DỰNG]"
                    : $"{pointCode} — {title}";
                tm.fontSize = 48;
                tm.characterSize = 0.036f;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.alignment = TextAlignment.Center;
                tm.fontStyle = FontStyle.Bold;
                tm.color = isReconstruction ? new Color(0.96f, 0.82f, 0.48f, 0.95f) : new Color(0.92f, 0.90f, 0.84f, 0.92f);
                labelVisual = labelGo.transform;
            }
        }

        private void Update()
        {
            // Nhãn xoay hướng về Camera để dễ đọc
            var cam = Camera.main;
            if (cam != null && labelVisual != null)
            {
                Vector3 dir = labelVisual.position - cam.transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f) labelVisual.rotation = Quaternion.LookRotation(dir);
            }

            // MP-03 Echo: đếm ngược 60–90 giây sau khi kích hoạt ở năm 1972 để tự động đưa Hải trở về Hiện tại
            if (echoCountdownActive)
            {
                echoRemaining -= Time.deltaTime;
                ActiveEchoSecondsRemaining = Mathf.Max(0f, echoRemaining);
                if (echoRemaining <= 0f)
                {
                    echoCountdownActive = false;
                    ActiveEchoSecondsRemaining = -1f;
                    TimelineCutsceneController.Instance?.PlayNamedCutscene("Echo_ReturnPresent");
                }
            }
        }

        private bool touchObjectSpawned;

        private async void SpawnTouchObjectAsync(string fileName, float maxDim)
        {
            if (touchObjectSpawned) return;
            touchObjectSpawned = true;
            string path = Return72ModelPaths.Resolve(fileName);
            if (!Return72ModelPaths.Exists(path)) return;
            var holder = new GameObject("MP_TouchObject_" + pointCode);
            holder.transform.SetParent(transform, false);
            bool ok = await Return72RuntimeGltfCache.InstantiateIntoAsync(path, holder.transform);
            if (!ok || holder == null) return;
            var rs = holder.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return;
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            float d = Mathf.Max(b.size.x, b.size.y, b.size.z);
            if (d > 0.001f) holder.transform.localScale = Vector3.one * (maxDim / d);
            // Đặt nằm trên mặt đất giữa vòng ký ức, hơi nghiêng như vừa bị bỏ lại.
            holder.transform.localRotation = Quaternion.Euler(0f, 35f, 78f);
            Bounds wb = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) wb.Encapsulate(rs[i].bounds);
            holder.transform.position += new Vector3(0f, transform.position.y + 0.05f - wb.min.y, 0f);
        }

        private void OnMemoryPointActivated(PlayerController player)
        {
            SaveService.Instance.SetFlag("activated_" + pointCode, true);

            if (kind == MemoryPointKind.Echo)
            {
                if (GameManager.Instance != null && GameManager.Instance.CurrentEra == TimelineEra.War1972)
                {
                    echoCountdownActive = true;
                    echoRemaining = echoReturnSeconds;
                    ActiveEchoSecondsRemaining = echoRemaining;
                    MobileCombatSkillHUD.Instance?.ShowSubtleNotice(
                        $"MP-03 Điểm Vọng Bến Vượt: Ký ức sẽ lắng dần và đưa {RETURN72.Auth.Return72PlayerName.Current} về hiện tại sau {Mathf.RoundToInt(echoReturnSeconds)} giây...");

                    // Checklist H2-15: đoạn vọng theo Lựa chọn 02 — nhánh thuốc nghe giọng Tín; nhánh đạn im lặng,
                    // chỉ tiếng nước và một tiếng điện thoại rè rồi tắt.
                    if (pointCode == "MP-03" && SaveService.Instance.GetFlag("binary_choice_2_done"))
                    {
                        if (SaveService.Instance.GetFlag("binary_choice_2_branchB"))
                            RETURN72.Audio.AudioManager.Instance?.PlayRadioStatic(1.6f);
                        else
                            RETURN72.Characters.DialogueManager.Instance?.StartDialogue(RETURN72.World.Act2ThachHanStory.BuildMp03EchoTin(), "MP-03_Echo");
                    }
                }
                else
                {
                    echoCountdownActive = false;
                    ActiveEchoSecondsRemaining = -1f;
                    // Nếu đang ở hiện tại và chạm MP-03 sau khi đã bắt đầu, có thể nghe lại tiếng vọng hoặc quay về hiện tại
                    TimelineCutsceneController.Instance?.PlayNamedCutscene("Echo_ReturnPresent");
                }
                SaveService.Instance.SaveToDisk(player != null ? player.transform : null);
                return;
            }

            // Ở năm 1972 sau khi hoàn thành Lựa chọn 01, chạm MP-01 là Điểm cuối Hồi 1 -> ghi cờ hoàn thành hồi (không phát lại banner mở đầu Hồi 1)
            if (pointCode == "MP-01" && SaveService.Instance.GetFlag("binary_choice_1_done") &&
                GameManager.Instance != null && GameManager.Instance.CurrentEra == TimelineEra.War1972)
            {
                SaveService.Instance.SetFlag("act1_endpoint_reached", true);
                SaveService.Instance.SetFlag("cutscene_" + cutsceneId, true);
                SaveService.Instance.SaveToDisk(player != null ? player.transform : null);
                return;
            }

            // Checklist H1-15: sau Lựa chọn 01, chạm lại MP-01 ở hiện tại thì nghe ECHO giọng Bộ đội 1 theo nhánh,
            // rồi tự chọn ở lại hiện tại hay trở lại ký ức.
            if (pointCode == "MP-01" && SaveService.Instance.GetFlag("binary_choice_1_done") &&
                GameManager.Instance != null && GameManager.Instance.CurrentEra == TimelineEra.Present2020s &&
                RETURN72.Characters.DialogueManager.Instance != null)
            {
                RETURN72.Characters.DialogueManager.Instance.StartDialogue(
                    RETURN72.World.Act1CuaDongStory.BuildMp01Echo(cutsceneId), "MP-01_Echo");
                SaveService.Instance.SaveToDisk(player != null ? player.transform : null);
                return;
            }

            // H3-07: MP-04 ở hiện tại → khối 50 giây ký ức vọng dần, rồi mới vào Hồi 03.
            if (pointCode == "MP-04" && GameManager.Instance != null && GameManager.Instance.CurrentEra == TimelineEra.Present2020s)
            {
                RETURN72.World.Act3MemoryBleed.Begin(cutsceneId);
                SaveService.Instance.SaveToDisk(player != null ? player.transform : null);
                return;
            }

            // H3-16: ở 1972, Duyên đã trao sổ mà chưa xem cảnh Cửa Tây → chạm MP-05 chỉ đẩy cảnh sang bước máy quay đứng yên;
            // cảnh tự chuyển sang Hồi 04 khi xong.
            if (pointCode == "MP-05" && GameManager.Instance != null && GameManager.Instance.CurrentEra == TimelineEra.War1972 &&
                RETURN72.World.Act3CuaTayRearguard.ShouldBegin(SaveService.Instance.GetFlag))
            {
                if (!RETURN72.World.Act3CuaTayRearguard.Active) RETURN72.World.Act3CuaTayRearguard.Begin();
                RETURN72.World.Act3CuaTayRearguard.EndControlNow();
                return;
            }

            TimelineCutsceneController.Instance?.PlayNamedCutscene(cutsceneId);
            SaveService.Instance.SaveToDisk(player != null ? player.transform : null);
        }
    }
}
