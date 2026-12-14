using RETURN72.Audio;
using RETURN72.Core;
using RETURN72.Player;
using UnityEngine;

namespace RETURN72.Gameplay
{
    /// <summary>
    /// Hệ thống Pháo kích theo đợt trong năm 1972 (chuyển nội dung lịch sử thành gameplay sinh tồn):
    /// - Cứ mỗi 28–42 giây ngoài thực địa 1972, phát còi rít báo pháo kích trước 4,2 giây để Hải kịp cúi nấp [C] hoặc áp sát hầm chữ A / công sự bao cát.
    /// - Nếu nấp kịp -> An toàn ("Nấp công sự kịp thời — an toàn qua đợt pháo kích!").
    /// - Nếu đứng lộ thiên gần điểm nổ -> Chấn động trầm (tiêu hao Sức người, rung camera, chớp đỏ sẫm mép màn hình — tuyệt đối không máu me hay biếm họa).
    /// - Checklist H1-13: mỗi lần vào 1972, các đợt pháo dày dần (khoảng cách ngắn lại, nhiều quả hơn), nhạc và nền 1972 dâng theo.
    /// - Checklist H1-08: nổ gần thì ù tai (âm thanh nhỏ và đục đi, có tiếng ù), nặng hơn khi đứng lộ thiên.
    /// </summary>
    [DisallowMultipleComponent]
    public class ArtilleryBarrageSystem : MonoBehaviour
    {
        public static ArtilleryBarrageSystem Instance { get; private set; }
        public static bool IsWarningActive { get; private set; }
        public static float WarningTimeLeft { get; private set; }

        private float nextBarrageTimer = 24f;
        private int shellsRemainingInSalvo;
        private float salvoShellTimer;
        private Vector3 pendingTargetCenter;
        private PlayerController player;
        private Texture2D flashSphereMatTex;
        private Material shellDirtMat;
        private Material shellFireMat;
        private int barragesThisVisit;      // số đợt pháo kể từ lần vào 1972 gần nhất
        private const int BarragesToPeak = 5;

        /// <summary>Mức dồn dập hiện tại 0..1 (0 = đợt đầu, 1 = từ đợt thứ 6 trở đi).</summary>
        public float Intensity => Mathf.Clamp01(barragesThisVisit / (float)BarragesToPeak);

        /// <summary>Checklist H3-02: khi đang làm việc montage (tát nước, gia cố…) pháo thưa đi — nhân khoảng chờ giữa hai đợt.</summary>
        public static float CalmIntervalFactor { get; set; } = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureInstance()
        {
            if (Instance != null) return;
            var go = new GameObject("RETURN72_ArtilleryBarrageSystem");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<ArtilleryBarrageSystem>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void Update()
        {
            if (GameManager.Instance == null ||
                GameManager.Instance.CurrentEra != TimelineEra.War1972 ||
                GameManager.Instance.State != GameState.Playing ||
                GameManager.Instance.CurrentAct >= 4)
            {
                IsWarningActive = false;
                if (GameManager.Instance == null || GameManager.Instance.CurrentEra != TimelineEra.War1972)
                {
                    barragesThisVisit = 0;   // về hiện tại: lần sau vào 1972 lại bắt đầu thưa
                    shellsRemainingInSalvo = 0;
                }
                return;
            }

            if (RETURN72.Characters.DialogueManager.Instance != null &&
                RETURN72.Characters.DialogueManager.Instance.IsDialogueOpen)
            {
                return;
            }

            if (player == null)
            {
                player = FindAnyObjectByType<PlayerController>();
                if (player == null || !player.enabled) return;
            }

            float dt = Time.deltaTime;

            if (IsWarningActive)
            {
                WarningTimeLeft -= dt;
                if (WarningTimeLeft <= 0f)
                {
                    IsWarningActive = false;
                    shellsRemainingInSalvo = 3 + Mathf.RoundToInt(2f * Intensity);
                    salvoShellTimer = 0.05f;
                }
                return;
            }

            if (shellsRemainingInSalvo > 0)
            {
                salvoShellTimer -= dt;
                if (salvoShellTimer <= 0f)
                {
                    shellsRemainingInSalvo--;
                    salvoShellTimer = Random.Range(0.75f, 1.35f) * Mathf.Lerp(1f, 0.7f, Intensity);
                    DetonateNearbyShell();
                }
                return;
            }

            nextBarrageTimer -= dt / Mathf.Max(1f, CalmIntervalFactor);
            if (nextBarrageTimer <= 0f)
            {
                barragesThisVisit++;
                float k = Intensity;
                nextBarrageTimer = Random.Range(Mathf.Lerp(30f, 16f, k), Mathf.Lerp(44f, 24f, k));
                AudioManager.Instance?.SetWarIntensity(k);
                BeginBarrageWarning();
            }
        }

        private void BeginBarrageWarning()
        {
            IsWarningActive = true;
            WarningTimeLeft = 4.2f;
            Vector2 rnd = Random.insideUnitCircle.normalized * Random.Range(6f, 12f);
            pendingTargetCenter = player.transform.position + new Vector3(rnd.x, 0f, rnd.y);
            AudioManager.Instance?.PlayEraTransitionEcho();
            MobileCombatSkillHUD.Instance?.ShowSubtleNotice(
                "⚠ Địch bắn pháo kích! Hãy bấm [Cúi] hoặc áp sát Hầm chữ A / Bao cát để tránh mảnh đạn!");
        }

        private void DetonateNearbyShell()
        {
            if (player == null) return;
            Vector2 offset = Random.insideUnitCircle * 9.5f;
            Vector3 hitPos = pendingTargetCenter + new Vector3(offset.x, 0.15f, offset.y);
            SpawnShellImpactBurst(hitPos);
            RETURN72.World.War1972BunkerShakeZone.NotifyShellImpact(hitPos);   // checklist H2-07: đèn hầm chớp tắt, bụi rơi

            float distToPlayer = Vector2.Distance(
                new Vector2(player.transform.position.x, player.transform.position.z),
                new Vector2(hitPos.x, hitPos.z));

            bool inBunker = IsPlayerNearBunkerOrTrench(player.transform.position);
            bool inCover = player.IsCrouching || inBunker;
            AudioManager.Instance?.PlayShellImpact(distToPlayer);

            if (inCover)
            {
                player.SurvivalStats?.TriggerSolemnShock(0.28f);
                if (distToPlayer < 10f)
                {
                    AudioManager.Instance?.TriggerEarRinging(0.35f * Mathf.InverseLerp(10f, 2f, distToPlayer) + 0.1f, 1.6f);
                }
                if (shellsRemainingInSalvo == 0)
                {
                    MobileCombatSkillHUD.Instance?.ShowSubtleNotice(inBunker
                        ? "Nằm sát vách hầm — an toàn qua đợt pháo kích."
                        : "An toàn dưới công sự qua đợt pháo kích.");
                }
            }
            else if (distToPlayer < 13.5f)
            {
                AudioManager.Instance?.TriggerEarRinging(Mathf.Lerp(0.55f, 1f, Mathf.InverseLerp(13.5f, 3f, distToPlayer)), 3.2f);
                player.SurvivalStats?.TriggerSolemnShock(0.78f);
                if (player.SurvivalStats != null)
                {
                    player.SurvivalStats.ApplyConcussionStaminaLoss(28f);
                }
                MobileCombatSkillHUD.Instance?.ShowSubtleNotice("Sức ép pháo nổ gần! Hãy cúi thấp người [Cúi] hoặc tìm công sự.");
            }
            else
            {
                player.SurvivalStats?.TriggerSolemnShock(0.35f);
            }
        }

        private static bool IsPlayerNearBunkerOrTrench(Vector3 pos)
        {
            string[] coverKeys = { "HamChuA", "HamCuaDong", "HamQuanY", "HamDinhTinhTruong", "ChienHaoBaoCat", "U_GachDo", "GachDoCheHam", "GachDoBenVuot", "TuongGachVo" };
            foreach (var col in Physics.OverlapSphere(pos, 3.8f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (col == null) continue;
                string n = col.name;
                for (int i = 0; i < coverKeys.Length; i++)
                {
                    if (n.IndexOf(coverKeys[i], System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private void SpawnShellImpactBurst(Vector3 pos)
        {
            if (shellDirtMat == null)
            {
                shellDirtMat = Return72MobileGraphics.CreateUnlitTransparentMaterial("M_ShellDirtBurst", new Color(0.20f, 0.16f, 0.13f, 0.72f));
                shellFireMat = Return72MobileGraphics.CreateUnlitMaterial("M_ShellFlashCore", new Color(1.0f, 0.56f, 0.18f, 1f));
            }

            var flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flash.name = "ArtilleryFlash_Temp";
            flash.transform.position = pos + Vector3.up * 0.45f;
            flash.transform.localScale = Vector3.one * 2.1f;
            if (flash.GetComponent<Collider>() != null) Destroy(flash.GetComponent<Collider>());
            flash.GetComponent<MeshRenderer>().sharedMaterial = shellFireMat;
            Destroy(flash, 0.16f);

            var plume = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            plume.name = "ArtillerySmoke_Temp";
            plume.transform.position = pos + Vector3.up * 1.4f;
            plume.transform.localScale = new Vector3(2.4f, 4.2f, 2.4f);
            if (plume.GetComponent<Collider>() != null) Destroy(plume.GetComponent<Collider>());
            plume.GetComponent<MeshRenderer>().sharedMaterial = shellDirtMat;
            Destroy(plume, 1.35f);
        }
    }
}
