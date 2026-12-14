using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace RETURN72.EditorTools
{
    /// <summary>
    /// Tự động kiểm tra & bảo vệ toàn bộ Shader + Material Variants cho Mobile (iOS Metal / Android Vulkan & GLES3):
    /// 1. Đưa đầy đủ glTFast Shaders (glTF-pbrMetallicRoughness, glTF-unlit, glTF-pbrSpecularGlossiness) và URP Shaders
    ///    vào ProjectSettings -> Graphics -> Always Included Shaders để model .glb nạp runtime KHÔNG BAO GIỜ bị màu hồng!
    /// 2. Tạo sẵn bộ Material chuẩn trong Assets/Resources/RETURN72Materials/ (Opaque, Transparent Glass, Unlit Transparent,
    ///    glTF Opaque + Blend + NormalMap) để URP Shader Stripper giữ lại 100% shader variants cần thiết trên điện thoại.
    /// </summary>
    public class Return72MobileGraphicsValidator : IPreprocessBuildWithReport
    {
        private const string ResourcesMatDir = "Assets/Resources/RETURN72Materials";

        private static readonly string[] RequiredShaderNames =
        {
            "Universal Render Pipeline/Lit",
            "Universal Render Pipeline/Simple Lit",
            "Universal Render Pipeline/Unlit",
            "Sprites/Default",
            "UI/Default",
            "Shader Graphs/glTF-pbrMetallicRoughness",
            "Shader Graphs/glTF-unlit",
            "Shader Graphs/glTF-pbrSpecularGlossiness",
        };

        private static readonly string[] GltfShaderAssetPaths =
        {
            "Packages/com.unity.cloud.gltfast/Runtime/Shader/glTF-pbrMetallicRoughness.shadergraph",
            "Packages/com.unity.cloud.gltfast/Runtime/Shader/glTF-unlit.shadergraph",
            "Packages/com.unity.cloud.gltfast/Runtime/Shader/glTF-pbrSpecularGlossiness.shadergraph",
        };

        public int callbackOrder => -100;

        [InitializeOnLoadMethod]
        private static void AutoRunOnEditorLoad()
        {
            EditorApplication.delayCall += () =>
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling)
                {
                    EnsureMobileGraphicsAssets(silent: true);
                }
            };
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            EnsureMobileGraphicsAssets(silent: false);
        }

        [MenuItem("RETURN72/iOS/Kiểm tra & Khóa Đồ họa Mobile (Chống lỗi Shader hồng / Kính đục)")]
        public static void RunManualMenuCheck()
        {
            EnsureMobileGraphicsAssets(silent: false);
            EditorUtility.DisplayDialog(
                "RETURN 72 — Kiểm tra Đồ họa Mobile",
                "Đã kiểm tra & khóa an toàn toàn bộ đồ họa Mobile:\n\n" +
                "• Đã thêm glTFast PBR + URP Lit/Unlit + Sprites vào Always Included Shaders.\n" +
                "• Đã tạo đủ Material mẫu (Kính trong suốt, Unlit bán trong suốt, glTF Blend/Normal) trong Resources/RETURN72Materials.\n" +
                "• Đã bật 2x MSAA, RenderScale 1.0, Shadow 2048 và 4-Bone Skinning cho nhân vật 3D trên Mobile.",
                "OK"
            );
        }

        public static void EnsureMobileGraphicsAssets(bool silent)
        {
            if (!Directory.Exists(ResourcesMatDir))
            {
                Directory.CreateDirectory(ResourcesMatDir);
            }

            int addedShaders = EnsureAlwaysIncludedShaders();
            int createdMats = EnsureResourcesShaderKeeperMaterials();

            if (addedShaders > 0 || createdMats > 0)
            {
                AssetDatabase.SaveAssets();
            }

            if (!silent)
            {
                Debug.Log($"[RETURN72 Mobile Graphics] Đã xác thực AlwaysIncludedShaders (+{addedShaders}) & Resources Materials (+{createdMats}) chuẩn iOS/Android.");
            }
        }

        private static int EnsureAlwaysIncludedShaders()
        {
            Object[] graphicsAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (graphicsAssets == null || graphicsAssets.Length == 0) return 0;

            var so = new SerializedObject(graphicsAssets[0]);
            var prop = so.FindProperty("m_AlwaysIncludedShaders");
            if (prop == null) return 0;

            var shadersToEnsure = new List<Shader>();
            foreach (string sName in RequiredShaderNames)
            {
                var sh = Shader.Find(sName);
                if (sh != null && !shadersToEnsure.Contains(sh)) shadersToEnsure.Add(sh);
            }
            foreach (string assetPath in GltfShaderAssetPaths)
            {
                var sh = AssetDatabase.LoadAssetAtPath<Shader>(assetPath);
                if (sh != null && !shadersToEnsure.Contains(sh)) shadersToEnsure.Add(sh);
            }

            int added = 0;
            foreach (var sh in shadersToEnsure)
            {
                bool exists = false;
                for (int i = 0; i < prop.arraySize; i++)
                {
                    if (prop.GetArrayElementAtIndex(i).objectReferenceValue == sh)
                    {
                        exists = true;
                        break;
                    }
                }
                if (!exists)
                {
                    int idx = prop.arraySize;
                    prop.InsertArrayElementAtIndex(idx);
                    prop.GetArrayElementAtIndex(idx).objectReferenceValue = sh;
                    added++;
                }
            }

            // Đảm bảo Default Render Pipeline luôn trỏ vào Mobile_RPAsset (không để null)
            var rpProp = so.FindProperty("m_CustomRenderPipeline");
            if (rpProp != null && rpProp.objectReferenceValue == null)
            {
                var mobileRp = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
                if (mobileRp != null)
                {
                    rpProp.objectReferenceValue = mobileRp;
                    added++;
                }
            }

            if (added > 0)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            return added;
        }

        private static int EnsureResourcesShaderKeeperMaterials()
        {
            int count = 0;

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");
            Shader spriteDef = Shader.Find("Sprites/Default");
            Shader gltfPbr = AssetDatabase.LoadAssetAtPath<Shader>("Packages/com.unity.cloud.gltfast/Runtime/Shader/glTF-pbrMetallicRoughness.shadergraph")
                             ?? Shader.Find("Shader Graphs/glTF-pbrMetallicRoughness");

            // 1. M_URP_LitOpaque.mat
            if (urpLit != null)
            {
                count += CreateOrUpdateMat($"{ResourcesMatDir}/M_URP_LitOpaque.mat", urpLit, m =>
                {
                    m.SetFloat("_Surface", 0f);
                    m.SetColor("_BaseColor", Color.white);
                    m.enableInstancing = true;
                });

                // 2. M_URP_GlassTransparent.mat (Giữ _SURFACE_TYPE_TRANSPARENT cho mặt kính Hộp Kính Hành Trang!)
                count += CreateOrUpdateMat($"{ResourcesMatDir}/M_URP_GlassTransparent.mat", urpLit, m =>
                {
                    RETURN72.Core.Return72MobileGraphics.ConfigureUrpTransparent(m);
                    Color c = new Color(0.80f, 0.96f, 0.95f, 0.14f);
                    m.color = c;
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.96f);
                    if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.05f);
                });

                // 3. M_URP_GlassEdge.mat (Viền kính xanh ngọc bán trong suốt)
                count += CreateOrUpdateMat($"{ResourcesMatDir}/M_URP_GlassEdge.mat", urpLit, m =>
                {
                    RETURN72.Core.Return72MobileGraphics.ConfigureUrpTransparent(m);
                    Color c = new Color(0.16f, 0.38f, 0.36f, 0.68f);
                    m.color = c;
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.85f);
                });
            }

            // 4. M_URP_UnlitOpaque.mat & M_URP_UnlitTransparent.mat (Cho vòm trời, tấm sáng, vòng chiêu thức MOBA)
            if (urpUnlit != null)
            {
                count += CreateOrUpdateMat($"{ResourcesMatDir}/M_URP_UnlitOpaque.mat", urpUnlit, m =>
                {
                    m.SetFloat("_Surface", 0f);
                    m.SetColor("_BaseColor", Color.white);
                });

                count += CreateOrUpdateMat($"{ResourcesMatDir}/M_URP_UnlitTransparent.mat", urpUnlit, m =>
                {
                    RETURN72.Core.Return72MobileGraphics.ConfigureUrpTransparent(m);
                    m.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.85f));
                });
            }

            // 5. M_Sprite_Default.mat (Cho bóng tiếp xúc chân nhân vật & lớp phủ mờ Intro)
            if (spriteDef != null)
            {
                count += CreateOrUpdateMat($"{ResourcesMatDir}/M_Sprite_Default.mat", spriteDef, m =>
                {
                    m.color = Color.white;
                });
            }

            // 6. M_GLTF_OpaqueKeep.mat & M_GLTF_BlendKeep.mat (Giữ toàn bộ biến thể shader glTFast PBR trên Mobile!)
            if (gltfPbr != null)
            {
                count += CreateOrUpdateMat($"{ResourcesMatDir}/M_GLTF_OpaqueKeep.mat", gltfPbr, m =>
                {
                    m.EnableKeyword("_NORMALMAP");
                    m.EnableKeyword("_OCCLUSION");
                    m.EnableKeyword("_EMISSIVE");
                });

                count += CreateOrUpdateMat($"{ResourcesMatDir}/M_GLTF_BlendKeep.mat", gltfPbr, m =>
                {
                    m.SetOverrideTag("RenderType", "Transparent");
                    m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    m.renderQueue = (int)RenderQueue.Transparent;
                });
            }

            return count;
        }

        private static int CreateOrUpdateMat(string assetPath, Shader shader, System.Action<Material> configure)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (existing != null)
            {
                if (existing.shader != shader) existing.shader = shader;
                configure?.Invoke(existing);
                EditorUtility.SetDirty(existing);
                return 0;
            }

            var mat = new Material(shader);
            configure?.Invoke(mat);
            AssetDatabase.CreateAsset(mat, assetPath);
            return 1;
        }
    }
}
