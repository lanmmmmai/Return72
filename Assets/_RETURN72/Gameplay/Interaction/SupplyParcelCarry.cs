using RETURN72.Audio;
using RETURN72.Core;
using RETURN72.Player;
using UnityEngine;

namespace RETURN72.Gameplay
{
    /// <summary>
    /// Checklist H2-02 / H2-03 (Hồi 2, Bến Tả Kiên): ba kiện hàng — thuốc men, đạn dược, lương khô — chuyển từ bến đò về kho
    /// Hầm Dinh Tỉnh Trưởng. Sức mang chỉ đủ MỘT kiện mỗi lượt. Không có vòng sáng hay mũi tên HUD: người chơi nhận kiện bằng
    /// hình dạng (hòm thuốc, thùng đạn, bao lương khô) và nhớ vị trí kho.
    /// Cờ lưu: act2_parcel_{id}_delivered, act2_parcels_all_delivered.
    /// </summary>
    [DisallowMultipleComponent]
    public class SupplyParcelCarry : MonoBehaviour
    {
        public static readonly Vector3 StoreCenter = new Vector3(-102.2f, 0.06f, 42.6f);   // góc kho trong Hầm Dinh Tỉnh Trưởng
        public static readonly string[] AllIds = { "thuoc", "dan", "luong" };
        public const string AllDeliveredFlag = "act2_parcels_all_delivered";
        private const float DropRadius = 3.0f;

        /// <summary>Kiện đang được mang (sức mang: tối đa một kiện).</summary>
        public static SupplyParcelCarry Carried { get; private set; }

        private string parcelId;
        private string displayName;
        public string ParcelId => parcelId;
        public string DisplayName => displayName;
        private int storeSlot;
        private Transform visual;
        private Interactable interactable;
        private PlayerController carrier;
        private Vector3 dockPos;
        private Quaternion dockRot;
        private bool delivered;
        private bool pendingReturn;

        public void Configure(string id, string name, int slot, Transform visualRoot)
        {
            parcelId = id;
            displayName = name;
            storeSlot = slot;
            visual = visualRoot;
            if (visual != null) { dockPos = visual.position; dockRot = visual.rotation; }

            interactable = GetComponent<Interactable>();
            if (interactable == null) interactable = gameObject.AddComponent<Interactable>();
            interactable.InteractableId = "Act2_KienHang_" + id;
            interactable.ActionVerb = "Vác " + name;
            interactable.MaxDistance = 2.4f;
            interactable.Availability = EraAvailability.OnlyWar1972;
            interactable.Interacted -= OnPickUp;
            interactable.Interacted += OnPickUp;

            if (SaveService.Instance.GetFlag(FlagFor(id)))
            {
                delivered = true;
                interactable.enabled = false;
                PlaceInStore();
            }
        }

        public static string FlagFor(string id) => $"act2_parcel_{id}_delivered";

        /// <summary>
        /// H2-12 (đã chốt: thêm đạn/thuốc/nước): dòng tình trạng hậu cần cho HUD 1972 — không đổi định nghĩa Sức người/Sức mang.
        /// Thuốc: đang vác / ở kho / đã gửi anh Tín / đã mang đạn đi; Nước: bi đông móp đầy hay đã chuyền tay (vơi).
        /// </summary>
        public static string SupplyStatusLine()
        {
            var save = SaveService.Instance;
            string thuoc = "—";
            if (Carried != null && Carried.parcelId == "thuoc") thuoc = "đang vác";
            else if (save.GetFlag("binary_choice_2_done")) thuoc = save.GetFlag("binary_choice_2_branchB") ? "chờ chuyến sau" : "đã gửi anh Tín";
            else if (save.GetFlag(FlagFor("thuoc"))) thuoc = "1 hòm ở kho";

            string nuoc = save.HasItem(SaveService.AnchorCanteenItemId)
                ? (save.GetFlag("act2_canteen_passed") ? "bi đông vơi" : "bi đông đầy")
                : "chưa có";

            string line = $"Thuốc: {thuoc} | Nước: {nuoc}";
            if (Carried != null) line += $" | Vác: {Carried.displayName}";
            return line;
        }

        private void OnPickUp(PlayerController player)
        {
            if (delivered || player == null || Carried == this) return;
            if (Carried != null)
            {
                MobileCombatSkillHUD.Instance?.ShowSubtleNotice("Sức mang chỉ đủ một kiện. Đưa kiện đang vác về kho trước đã.");
                return;
            }
            if (player.IsCarrying)
            {
                MobileCombatSkillHUD.Instance?.ShowSubtleNotice("Đang dìu đồng đội, chưa vác thêm được.");
                return;
            }

            Carried = this;
            carrier = player;
            interactable.enabled = false;
            if (visual != null)
            {
                visual.SetParent(player.transform, worldPositionStays: true);
                visual.localPosition = new Vector3(0f, 1.15f, 0.42f);   // ôm trước ngực
                visual.localRotation = Quaternion.identity;
            }
            MobileCombatSkillHUD.Instance?.ShowSubtleNotice($"Đã vác {displayName}. Đưa về kho Hầm Dinh Tỉnh Trưởng.");
        }

        private void Update()
        {
            if (pendingReturn)
            {
                pendingReturn = false;
                ReturnToDock();
                return;
            }
            if (Carried != this || delivered) return;

            if (carrier == null)
            {
                carrier = FindAnyObjectByType<PlayerController>();
                if (carrier == null) return;
            }

            // Rời 1972 giữa chừng: kiện nằm lại chỗ cũ trên bến, lần sau vác lại.
            if (GameManager.Instance != null && GameManager.Instance.CurrentEra != TimelineEra.War1972)
            {
                ReturnToDock();
                return;
            }

            var p = carrier.transform.position;
            if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(StoreCenter.x, StoreCenter.z)) <= DropRadius)
            {
                Deliver();
            }
        }

        private void ReturnToDock()
        {
            Carried = null;
            carrier = null;
            if (visual != null)
            {
                visual.SetParent(transform, worldPositionStays: true);
                visual.SetPositionAndRotation(dockPos, dockRot);
                visual.gameObject.SetActive(true);
            }
            if (interactable != null) interactable.enabled = true;
        }

        private void Deliver()
        {
            delivered = true;
            Carried = null;
            PlaceInStore();
            SaveService.Instance.SetFlag(FlagFor(parcelId), true);

            int count = 0;
            foreach (var id in AllIds) if (SaveService.Instance.GetFlag(FlagFor(id))) count++;
            AudioManager.Instance?.PlayRelicPickupCue();
            if (count >= AllIds.Length)
            {
                SaveService.Instance.SetFlag(AllDeliveredFlag, true);
                MobileCombatSkillHUD.Instance?.ShowSubtleNotice("Đã đưa đủ ba kiện hàng vào kho hầm.");
            }
            else
            {
                MobileCombatSkillHUD.Instance?.ShowSubtleNotice($"Đã cất {displayName} vào kho ({count}/{AllIds.Length}).");
            }
            SaveService.Instance.SaveToDisk(carrier != null ? carrier.transform : null);
            carrier = null;
        }

        private void PlaceInStore()
        {
            if (visual == null) return;
            visual.SetParent(transform.parent, worldPositionStays: true);
            visual.position = StoreCenter + new Vector3(0.75f * (storeSlot - 1), 0f, 0f);
            visual.rotation = Quaternion.Euler(0f, 15f * storeSlot, 0f);
        }

        private void OnDisable()
        {
            // Gốc 1972 bị ẩn (đổi thời) khi đang vác: giấu kiện trên tay; Unity không cho đổi cha lúc đang tắt,
            // nên lần bật lại (về 1972) mới trả kiện về bến.
            if (Carried == this && !delivered)
            {
                Carried = null;
                carrier = null;
                if (visual != null) visual.gameObject.SetActive(false);
                pendingReturn = true;
            }
        }
    }
}
