using RETURN72.Audio;
using RETURN72.Core;
using RETURN72.Player;
using UnityEngine;

namespace RETURN72.Gameplay
{
    /// <summary>
    /// Điểm Quan Sát Trinh Sát (đúng vai trò trinh sát của Hải trong năm 1972):
    /// Cho phép Hải quan sát, ghi chép tọa độ cơ giới địch ngoài bờ hào hoặc trinh sát Bến Vượt & Tòa Dinh.
    /// </summary>
    [DisallowMultipleComponent]
    public class ReconScoutPoint : MonoBehaviour
    {
        private string reconId = "Recon_EastGate";
        private string promptTitle = "Quan sát & báo tọa độ M48/M113 địch ngoài Cửa Đông";
        private string reportMessage = "";
        private EraAvailability era = EraAvailability.OnlyWar1972;
        private Transform markerRing;

        public void Configure(string id, string verb, string report, EraAvailability avail = EraAvailability.OnlyWar1972)
        {
            reconId = id;
            promptTitle = verb;
            reportMessage = report;
            era = avail;
        }

        private void Start()
        {
            var inter = GetComponent<Interactable>();
            if (inter == null) inter = gameObject.AddComponent<Interactable>();
            inter.InteractableId = reconId;
            inter.ActionVerb = promptTitle;
            inter.MaxDistance = 2.6f;
            inter.Availability = era;
            inter.Interacted -= OnScouted;
            inter.Interacted += OnScouted;

            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "ReconRing_" + reconId;
            ring.transform.SetParent(transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            ring.transform.localScale = new Vector3(1.1f, 0.018f, 1.1f);
            if (ring.GetComponent<Collider>() != null) Destroy(ring.GetComponent<Collider>());
            ring.GetComponent<MeshRenderer>().sharedMaterial = Return72MobileGraphics.CreateUnlitTransparentMaterial(
                "M_ReconRing_" + reconId, new Color(0.55f, 0.84f, 0.56f, 0.42f));
            markerRing = ring.transform;
        }

        private void OnScouted(PlayerController player)
        {
            SaveService.Instance.SetFlag("scouted_" + reconId, true);
            AudioManager.Instance?.PlayRelicPickupCue();
            MobileCombatSkillHUD.Instance?.ShowSubtleNotice(reportMessage);
            SaveService.Instance.SaveToDisk(player != null ? player.transform : null);
        }
    }
}
