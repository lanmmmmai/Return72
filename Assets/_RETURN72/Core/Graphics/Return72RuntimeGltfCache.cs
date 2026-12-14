using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using GLTFast;
using UnityEngine;

namespace RETURN72.Core
{
    /// <summary>
    /// Bộ đệm nạp .glb tập trung trên iPhone / Android để chống tràn bộ nhớ iOS Jetsam (giới hạn 3 GB/tiến trình):
    /// - Mỗi file .glb chỉ được GltfImport nạp ĐÚNG 1 LẦN duy nhất vào bộ nhớ thay vì nạp lặp lại hàng trăm bản sao!
    /// - Trên thiết bị di động: tắt MipMap dư thừa (tiết kiệm 33% VRAM mỗi texture) và đẩy Mesh lên GPU với markNoLongerReadable=true
    ///   (giải phóng 50% bản sao đỉnh trên RAM CPU) đối với các vật thể tĩnh không biến dạng đỉnh.
    /// - Hỗ trợ giải phóng riêng từng model nặng (ví dụ ham_hanh_trang.glb sau khi rời Hầm Vòm) và dọn bộ nhớ khi đổi thời kỳ.
    /// </summary>
    public static class Return72RuntimeGltfCache
    {
        private class CachedEntry
        {
            public string FileKey;
            public GltfImport Importer;
            public GameObject StaticTemplate;
            public bool HasSkinnedOrLegacyAnim;
            public Task<bool> LoadingTask;
        }

        private static readonly Dictionary<string, CachedEntry> Cache =
            new Dictionary<string, CachedEntry>(StringComparer.OrdinalIgnoreCase);

        private static Transform templatePoolRoot;

        private static Transform EnsureTemplatePoolRoot()
        {
            if (templatePoolRoot != null) return templatePoolRoot;
            var go = new GameObject("_RETURN72_GltfSharedTemplatePool");
            go.SetActive(false); // Mọi bản mẫu bên trong luôn inactive, không tốn chi phí render/update
            UnityEngine.Object.DontDestroyOnLoad(go);
            templatePoolRoot = go.transform;
            return templatePoolRoot;
        }

        /// <summary>
        /// Dựng một bản sao từ file .glb dùng chung Texture & Mesh đã cache trong bộ nhớ.
        /// </summary>
        public static async Task<bool> InstantiateIntoAsync(string fullPath, Transform targetParent, bool keepCpuMeshReadable = false)
        {
            if (string.IsNullOrEmpty(fullPath) || targetParent == null) return false;
            if (!Return72ModelPaths.Exists(fullPath)) return false;

            string key = Path.GetFileName(fullPath).ToLowerInvariant();
            if (!Cache.TryGetValue(key, out var entry) || entry == null || (entry.Importer == null && entry.LoadingTask == null))
            {
                entry = new CachedEntry { FileKey = key };
                Cache[key] = entry;
                entry.LoadingTask = LoadEntryInternalAsync(entry, fullPath, keepCpuMeshReadable);
            }

            bool ok = await entry.LoadingTask;
            if (!ok || targetParent == null || entry.Importer == null) return false;

            // Nếu model có SkinnedMeshRenderer / Legacy Animation (nhân vật bước đi), dùng Importer.InstantiateMainSceneAsync
            // để glTFast gán đúng AnimationClips lên từng nhân vật nhưng VẪN DÙNG CHUNG 100% Texture & Mesh trong Importer!
            if (entry.HasSkinnedOrLegacyAnim || entry.StaticTemplate == null)
            {
                bool instAnimOk = await entry.Importer.InstantiateMainSceneAsync(targetParent);
                if (instAnimOk && targetParent != null)
                {
                    SanitizeLoadedMaterials(targetParent.gameObject);
                }
                return instAnimOk;
            }

            // Với mọi công trình/đạo cụ tĩnh (tường, cổng, cây, bao cát, xe tăng...): nhân bản siêu nhẹ từ StaticTemplate!
            var clone = UnityEngine.Object.Instantiate(entry.StaticTemplate, targetParent, false);
            clone.name = entry.StaticTemplate.name;
            clone.transform.localPosition = Vector3.zero;
            clone.transform.localRotation = Quaternion.identity;
            clone.transform.localScale = Vector3.one;
            clone.SetActive(true);
            return true;
        }

        /// <summary>
        /// Khử hiện tượng loang trắng / bóng kim loại giả ("chỗ trắng chỗ màu") trên các model .glb nhập qua glTFast
        /// do metallicFactor=1.0 và metallicRoughnessTexture AI phản chiếu bầu trời xám trắng khi không có ReflectionProbe.
        /// </summary>
        private static void SanitizeLoadedMaterials(GameObject root)
        {
            if (root == null) return;
            Material sharedGlassMat = null;
            Material sharedGlassEdgeMat = null;

            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                var mats = r.sharedMaterials;
                bool swappedArray = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;

                    // Tự động chuyển mọi vật liệu kính (chụp đèn bão dendau.glb, hộp kính Hầm Vòm) sang URP Glass trong suốt chuẩn mobile
                    if (m.name.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        bool isEdge = m.name.IndexOf("Edge", StringComparison.OrdinalIgnoreCase) >= 0;
                        if (isEdge)
                        {
                            if (sharedGlassEdgeMat == null) sharedGlassEdgeMat = Return72MobileGraphics.CreateGlassMaterial(isEdgeTrim: true);
                            mats[i] = sharedGlassEdgeMat;
                        }
                        else
                        {
                            if (sharedGlassMat == null) sharedGlassMat = Return72MobileGraphics.CreateGlassMaterial(isEdgeTrim: false);
                            mats[i] = sharedGlassMat;
                        }
                        swappedArray = true;
                        continue;
                    }

                    m.enableInstancing = true;

                    bool isAuthoredPbr = m.name.StartsWith("M_", StringComparison.Ordinal);
                    float targetMetal = isAuthoredPbr ? 0.08f : 0.03f;
                    float targetRough = isAuthoredPbr ? 0.74f : 0.88f;

                    if (m.HasProperty("metallicFactor")) m.SetFloat("metallicFactor", targetMetal);
                    if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", targetMetal);
                    if (m.HasProperty("roughnessFactor")) m.SetFloat("roughnessFactor", targetRough);
                    if (m.HasProperty("_Roughness")) m.SetFloat("_Roughness", targetRough);
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 1f - targetRough);
                    if (!isAuthoredPbr)
                    {
                        if (m.HasProperty("metallicRoughnessTexture")) m.SetTexture("metallicRoughnessTexture", null);
                        if (m.HasProperty("_MetallicGlossMap")) m.SetTexture("_MetallicGlossMap", null);
                    }

                    // Đảm bảo hệ số nhân màu cơ bản là trắng tinh (1,1,1,1) khi đã có texture màu để màu sắc đồng đều
                    bool hasColorTex = (m.HasProperty("baseColorTexture") && m.GetTexture("baseColorTexture") != null)
                                    || (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null)
                                    || m.mainTexture != null;
                    if (hasColorTex)
                    {
                        if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", Color.white);
                        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
                        if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
                    }
                }
                if (swappedArray)
                {
                    r.sharedMaterials = mats;
                }
            }
        }

        private static async Task<bool> LoadEntryInternalAsync(CachedEntry entry, string fullPath, bool keepCpuMeshReadable)
        {
            var deferAgent = new UninterruptedDeferAgent();
            var gltf = new GltfImport(null, deferAgent);
            var settings = new ImportSettings
            {
                AnimationMethod = AnimationMethod.Legacy,
                // Trên mobile tắt tạo chuỗi mipmap RGBA32 không nén để giảm ngay 33% RAM cho toàn bộ texture runtime
                GenerateMipMaps = false
            };

            bool loaded = await gltf.Load(Return72ModelPaths.ToUri(fullPath), settings);
            if (!loaded)
            {
                gltf.Dispose();
                return false;
            }

            entry.Importer = gltf;

            // Dựng thử 1 bản mẫu vào kho ẩn để kiểm tra có xương/animation không và tối ưu GPU Instancing + giải phóng RAM CPU của Mesh
            var pool = EnsureTemplatePoolRoot();
            var tpl = new GameObject(Path.GetFileNameWithoutExtension(fullPath) + "_SharedTpl");
            tpl.transform.SetParent(pool, false);

            bool instOk = await gltf.InstantiateMainSceneAsync(tpl.transform);
            if (!instOk)
            {
                UnityEngine.Object.Destroy(tpl);
                return false;
            }

            bool hasSkinOrAnim = tpl.GetComponentInChildren<SkinnedMeshRenderer>(true) != null
                                 || tpl.GetComponentInChildren<Animation>(true) != null
                                 || fullPath.IndexOf("xekhach", StringComparison.OrdinalIgnoreCase) >= 0;

            // daituongniem dùng MeshCollider (bậc thềm Đài tưởng niệm): mesh phải còn đọc được trên CPU, nếu không
            // MeshCollider báo "mesh has been marked as non-accessible" và người chơi đi xuyên qua bậc.
            bool needsCpuVerts = keepCpuMeshReadable
                                 || fullPath.IndexOf("daituongniem", StringComparison.OrdinalIgnoreCase) >= 0
                                 || fullPath.IndexOf("duongdi_cau", StringComparison.OrdinalIgnoreCase) >= 0
                                 || fullPath.IndexOf("xekhach", StringComparison.OrdinalIgnoreCase) >= 0;

            entry.HasSkinnedOrLegacyAnim = hasSkinOrAnim;
            SanitizeLoadedMaterials(tpl);

            if (!hasSkinOrAnim)
            {
                if (!needsCpuVerts)
                {
                    foreach (var mf in tpl.GetComponentsInChildren<MeshFilter>(true))
                    {
                        if (mf != null && mf.sharedMesh != null && mf.sharedMesh.isReadable)
                        {
                            mf.sharedMesh.RecalculateBounds();
                            mf.sharedMesh.UploadMeshData(markNoLongerReadable: true);
                        }
                    }
                }
                entry.StaticTemplate = tpl;
            }
            else
            {
                // Đối với nhân vật có xương thì giữ Importer, xóa bản mẫu ẩn thừa
                UnityEngine.Object.Destroy(tpl);
                entry.StaticTemplate = null;
            }

            return true;
        }

        /// <summary>
        /// Giải phóng hoàn toàn Texture, Mesh và NativeArray của một file .glb không còn dùng nữa (ví dụ Hầm Vòm sau khi sang 1972).
        /// </summary>
        public static void ReleaseModelByFileName(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return;
            string key = Path.GetFileName(fileName).ToLowerInvariant();
            if (!Cache.TryGetValue(key, out var entry)) return;

            Cache.Remove(key);
            if (entry.StaticTemplate != null)
            {
                UnityEngine.Object.Destroy(entry.StaticTemplate);
            }
            if (entry.Importer != null)
            {
                entry.Importer.Dispose();
            }
        }

        /// <summary>
        /// Giải phóng bộ nhớ các model độc quyền của thời kỳ cũ khi chuyển hẳn sang thời kỳ mới.
        /// </summary>
        public static async void TrimUnusedMemoryAsync(params string[] releaseFiles)
        {
            if (releaseFiles != null)
            {
                for (int i = 0; i < releaseFiles.Length; i++)
                {
                    ReleaseModelByFileName(releaseFiles[i]);
                }
            }
            await Task.Yield();
            Resources.UnloadUnusedAssets();
            GC.Collect();
        }
    }
}
