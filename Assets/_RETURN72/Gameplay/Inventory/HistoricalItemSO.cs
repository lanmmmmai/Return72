using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using GLTFast;
using RETURN72.Core;
using UnityEngine;

namespace RETURN72.Gameplay
{
    [CreateAssetMenu(menuName = "RETURN72/Inventory/Historical Item", fileName = "Item_New")]
    public class HistoricalItemSO : ScriptableObject
    {
        public string itemId = SaveService.AnchorCanteenItemId;
        public string displayName = "Chiếc bi đông nhôm móp (A3)";
        public string eraLabel = "Mùa hè 1972";
        public string modelFileName = "binhnuoc.glb";
        [TextArea(3, 6)]
        public string historicalDescription = "";
        public string sourceReference = "";
    }

    /// <summary>
    /// Danh mục các Kỷ vật lịch sử Thành cổ Quảng Trị (gồm Vật neo A3: Chiếc bi đông móp đi xuyên suốt 3 nhiệm vụ).
    /// </summary>
    public static class HistoricalItemCatalog
    {
        public struct RelicDefinition
        {
            public string ItemId;
            public string DisplayName;
            public string EraLabel;
            public string ModelFile;
            public string Description;
            public string SourceCitation;
        }

        public static readonly RelicDefinition[] AllRelics =
        {
            new RelicDefinition
            {
                ItemId = SaveService.AnchorCanteenItemId,
                DisplayName = "Chiếc bi đông nhôm móp (Kỷ vật A3)",
                EraLabel = "Tháng 7/1972 — Thành cổ Quảng Trị",
                ModelFile = "binhnuoc.glb",
                Description = "Chiếc bi đông nhôm quân dụng móp một vệt sâu do mảnh pháo găm ngang sườn nhưng vẫn giữ được ngụm nước ngọt cuối cùng chuyền tay nhau dưới chiến hào Thành cổ. Kỷ vật neo kết nối ba chặng ký ức của Hải từ Cửa Đông, Hầm Dinh Tỉnh Trưởng tới Bến Vượt sông Thạch Hãn.",
                SourceCitation = "Tư liệu hiện vật Bảo tàng Thành cổ Quảng Trị — Nhóm hiện vật 'Hành trang người lính'."
            },
            new RelicDefinition
            {
                ItemId = "Item_MuCoi72",
                DisplayName = "Chiếc mũ cối lính sinh viên",
                EraLabel = "Mùa hè 1972",
                ModelFile = "mucoi.glb",
                Description = "Chiếc mũ cối bọc vải xanh bạc màu sương gió, bên trong vành mũ còn nét mực ghi vội tên người chiến sĩ sinh viên xếp bút nghiên vào chiến trường Quảng Trị.",
                SourceCitation = "Trưng bày chuyên đề Chiến sĩ Sinh viên Thành cổ Quảng Trị 1972."
            },
            new RelicDefinition
            {
                ItemId = "Item_SoTay72",
                DisplayName = "Cuốn sổ tay chiến trường nhòe nước mưa",
                EraLabel = "Tháng 8/1972 — Bờ Nam sông Thạch Hãn",
                ModelFile = "sotay.glb",
                Description = "Cuốn sổ nhỏ bọc nilon ghi chép sơ đồ trinh sát và những dòng thư chưa kịp gửi về quê nhà trong những ngày mưa tầm tã cuối tháng Tám năm 1972.",
                SourceCitation = "Tổng hợp từ sưu tập 'Những bức thư Thành cổ Quảng Trị', NXB Quân đội Nhân dân."
            },
            new RelicDefinition
            {
                ItemId = "Item_DenDauHam",
                DisplayName = "Chiếc đèn dầu tự chế dưới hầm phẫu thuật",
                EraLabel = "1972 — Hầm Dinh Tỉnh Trưởng (RECONSTRUCTION)",
                ModelFile = "dendau.glb",
                Description = "Chiếc đèn nhỏ làm từ lọ thủy tinh thuốc tiêm và vỏ đạn đồng, soi sáng những ca băng bó cấp cứu suốt ngày đêm dưới căn hầm ngầm phía Tây Thành cổ.",
                SourceCitation = "Hồi ký Quân y mặt trận Quảng Trị 1972 (Tái dựng nghệ thuật)."
            }
        };

        public static bool TryGetDefinition(string itemId, out RelicDefinition def)
        {
            for (int i = 0; i < AllRelics.Length; i++)
            {
                if (string.Equals(AllRelics[i].ItemId, itemId, StringComparison.OrdinalIgnoreCase))
                {
                    def = AllRelics[i];
                    return true;
                }
            }
            def = default;
            return false;
        }

        public static bool GrantItemById(string itemId)
        {
            if (!SaveService.Instance.AddItem(itemId)) return false;

            if (TryGetDefinition(itemId, out var def))
            {
                EventBus.Publish(new ItemCollectedEvent
                {
                    ItemId = def.ItemId,
                    DisplayName = def.DisplayName,
                    HistoricalNote = def.Description,
                    SourceReference = def.SourceCitation
                });
            }
            else
            {
                EventBus.Publish(new ItemCollectedEvent
                {
                    ItemId = itemId,
                    DisplayName = itemId,
                    HistoricalNote = "",
                    SourceReference = ""
                });
            }
            SaveService.Instance.SaveToDisk();
            return true;
        }
    }

    /// <summary>
    /// Vật phẩm kỷ vật đặt trong thế giới 3D (ví dụ Chiếc bi đông móp A3).
    /// Tự động ẩn nếu người chơi đã nhặt trước đó trong SaveService.
    /// </summary>
    [DisallowMultipleComponent]
    public class CollectibleItem : MonoBehaviour
    {
        [SerializeField] private string itemId = SaveService.AnchorCanteenItemId;
        [SerializeField] private float targetModelSize = 0.34f;
        [SerializeField] private EraAvailability availability = EraAvailability.OnlyWar1972;

        private GameObject markerGlow;

        public void Configure(string id, float visualSize, EraAvailability era)
        {
            itemId = id;
            targetModelSize = visualSize;
            availability = era;
        }

        private async void Start()
        {
            if (SaveService.Instance.HasItem(itemId))
            {
                gameObject.SetActive(false);
                return;
            }

            HistoricalItemCatalog.TryGetDefinition(itemId, out var def);
            string label = string.IsNullOrEmpty(def.DisplayName) ? itemId : def.DisplayName;
            string glb = string.IsNullOrEmpty(def.ModelFile) ? "binhnuoc.glb" : def.ModelFile;

            var inter = GetComponent<Interactable>();
            if (inter == null) inter = gameObject.AddComponent<Interactable>();
            inter.InteractableId = itemId;
            inter.ActionVerb = $"Nhặt {label}";
            inter.MaxDistance = 2.5f;
            inter.Availability = availability;
            inter.Interacted -= OnPickedUp;
            inter.Interacted += OnPickedUp;

            await SpawnVisualModelAsync(glb);
            CreateSubtleBeaconRing();
        }

        private Transform visualHolder;

        private async Task SpawnVisualModelAsync(string glbName)
        {
            string fullPath = Return72ModelPaths.Resolve(glbName);
            if (!Return72ModelPaths.Exists(fullPath)) return;

            var holder = new GameObject("RelicMesh_" + itemId);
            holder.transform.SetParent(transform, false);
            bool ok = await Return72RuntimeGltfCache.InstantiateIntoAsync(fullPath, holder.transform);
            if (!ok || this == null || holder == null)
            {
                if (holder != null) Destroy(holder);
                return;
            }

            var renderers = holder.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                float maxD = Mathf.Max(b.size.x, b.size.y, b.size.z);
                if (maxD > 0.005f)
                {
                    holder.transform.localScale = Vector3.one * (targetModelSize / maxD);
                }

                Bounds wb = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) wb.Encapsulate(renderers[i].bounds);
                holder.transform.position += new Vector3(0f, (transform.position.y + 0.045f) - wb.min.y, 0f);
            }
            visualHolder = holder.transform;
        }

        private void CreateSubtleBeaconRing()
        {
            markerGlow = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            markerGlow.name = "RelicSubtleHighlight";
            markerGlow.transform.SetParent(transform, false);
            markerGlow.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            markerGlow.transform.localScale = new Vector3(0.75f, 0.015f, 0.75f);
            var col = markerGlow.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var mr = markerGlow.GetComponent<MeshRenderer>();
            mr.sharedMaterial = Return72MobileGraphics.CreateUnlitTransparentMaterial(
                "M_RelicGlow", new Color(0.92f, 0.80f, 0.45f, 0.42f));
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private void Update()
        {
            if (markerGlow != null)
            {
                float s = 0.72f + Mathf.Sin(Time.time * 2.4f) * 0.08f;
                markerGlow.transform.localScale = new Vector3(s, 0.015f, s);
            }
            if (visualHolder != null)
            {
                visualHolder.Rotate(0f, 22f * Time.deltaTime, 0f, Space.Self);
            }
        }

        private void OnPickedUp(RETURN72.Player.PlayerController player)
        {
            HistoricalItemCatalog.GrantItemById(itemId);
            RETURN72.Audio.AudioManager.Instance?.PlayRelicPickupCue();
            gameObject.SetActive(false);
        }
    }
}
