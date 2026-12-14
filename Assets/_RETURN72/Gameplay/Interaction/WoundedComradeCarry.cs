using RETURN72.Audio;
using RETURN72.Core;
using RETURN72.Player;
using UnityEngine;

namespace RETURN72.Gameplay
{
    /// <summary>
    /// Cơ chế gameplay Hồi 2 tại Cửa Tây / Hầm Dinh Tỉnh Trưởng (tái dựng):
    /// Hải tiếp cận chiến sĩ bị thương nằm gần chốt Tây -> bấm Tương tác [E] để cõng/vác đồng đội
    /// (kích hoạt animation Carry 35 xương + tiêu hao Sức người) -> đưa về Trạm phẫu thuật MP-02.
    /// </summary>
    [DisallowMultipleComponent]
    public class WoundedComradeCarry : MonoBehaviour
    {
        public static readonly Vector3 ComradeStartPos = new Vector3(-84.0f, 0.06f, 48.5f);
        public static readonly Vector3 SurgicalCotDropPos = new Vector3(-106.5f, 0.08f, 46.5f);

        private bool isBeingCarried;
        private bool isRescued;
        private Transform visualRoot;
        private Transform dropBeacon;
        private Interactable interactable;
        private PlayerController carrierPlayer;

        private async void Start()
        {
            if (SaveService.Instance.GetFlag("rescued_wounded_comrade"))
            {
                isRescued = true;
                gameObject.SetActive(false);
                return;
            }

            interactable = GetComponent<Interactable>();
            if (interactable == null) interactable = gameObject.AddComponent<Interactable>();
            interactable.InteractableId = "WoundedComrade_MP02";
            interactable.ActionVerb = "Đỡ đồng đội bị thương về Hầm Phẫu Thuật (MP-02)";
            interactable.MaxDistance = 2.6f;
            interactable.Availability = EraAvailability.OnlyWar1972;
            interactable.Interacted -= OnStartCarry;
            interactable.Interacted += OnStartCarry;

            string glbPath = Return72ModelPaths.Resolve("bodoi1.glb");
            if (Return72ModelPaths.Exists(glbPath))
            {
                var holder = new GameObject("WoundedComrade_Visual");
                holder.transform.SetParent(transform, false);
                bool ok = await Return72RuntimeGltfCache.InstantiateIntoAsync(glbPath, holder.transform);
                if (ok && holder != null)
                {
                    visualRoot = holder.transform;
                    // Đặt tư thế ngồi tựa / quỳ nghỉ bên bao cát (tôn nghiêm, không máu me)
                    visualRoot.localScale = Vector3.one * 0.92f;
                    visualRoot.localPosition = new Vector3(0f, -0.45f, 0f);
                    visualRoot.localRotation = Quaternion.Euler(-22f, 95f, 0f);
                    var anim = visualRoot.GetComponentInChildren<Animation>(true);
                    if (anim != null && anim.GetClip("Idle") != null)
                    {
                        anim.Play("Idle");
                    }
                }
            }
        }

        private void OnStartCarry(PlayerController player)
        {
            if (isBeingCarried || isRescued || player == null) return;
            isBeingCarried = true;
            carrierPlayer = player;

            if (interactable != null) interactable.enabled = false;
            if (visualRoot != null) visualRoot.gameObject.SetActive(false);

            if (player.SurvivalStats != null)
            {
                player.SurvivalStats.IsCarryingComrade = true;
            }

            CreateDropBeacon();
            MobileCombatSkillHUD.Instance?.ShowSubtleNotice(
                "Đang dìu đồng đội bị thương — hãy đưa anh về Trạm phẫu thuật Hầm Dinh Tỉnh Trưởng (tái dựng)!");
        }

        private void CreateDropBeacon()
        {
            if (dropBeacon != null) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "SurgicalCot_DropBeacon";
            go.transform.position = SurgicalCotDropPos + new Vector3(0f, 0.05f, 0f);
            go.transform.localScale = new Vector3(2.8f, 0.03f, 2.8f);
            if (go.GetComponent<Collider>() != null) Destroy(go.GetComponent<Collider>());
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = Return72MobileGraphics.CreateUnlitTransparentMaterial(
                "M_SurgicalDropBeacon", new Color(0.95f, 0.78f, 0.35f, 0.45f));
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dropBeacon = go.transform;
        }

        private void Update()
        {
            if (!isBeingCarried || isRescued) return;

            if (carrierPlayer == null)
            {
                carrierPlayer = FindAnyObjectByType<PlayerController>();
                if (carrierPlayer == null) return;
            }

            Vector2 pXZ = new Vector2(carrierPlayer.transform.position.x, carrierPlayer.transform.position.z);
            Vector2 cotXZ = new Vector2(SurgicalCotDropPos.x, SurgicalCotDropPos.z);
            if (Vector2.Distance(pXZ, cotXZ) <= 3.4f)
            {
                CompleteRescue();
            }
        }

        private void CompleteRescue()
        {
            isBeingCarried = false;
            isRescued = true;

            if (carrierPlayer != null && carrierPlayer.SurvivalStats != null)
            {
                carrierPlayer.SurvivalStats.IsCarryingComrade = false;
            }
            if (dropBeacon != null)
            {
                Destroy(dropBeacon.gameObject);
                dropBeacon = null;
            }

            // Đặt đồng đội nằm nghỉ an toàn cạnh giường bệnh trạm phẫu thuật
            if (visualRoot != null)
            {
                visualRoot.SetParent(null, false);
                visualRoot.position = SurgicalCotDropPos + new Vector3(0.4f, -0.35f, 0f);
                visualRoot.rotation = Quaternion.Euler(-20f, 15f, 0f);
                visualRoot.gameObject.SetActive(true);
            }

            AudioManager.Instance?.PlayRelicPickupCue();
            SaveService.Instance.SetFlag("rescued_wounded_comrade", true);
            SaveService.Instance.SaveToDisk(carrierPlayer != null ? carrierPlayer.transform : null);

            MobileCombatSkillHUD.Instance?.ShowSubtleNotice(
                "Bộ đội nữ 1: Đặt anh ấy xuống đây. Nhẹ thôi.");
            gameObject.SetActive(false);
        }
    }
}
