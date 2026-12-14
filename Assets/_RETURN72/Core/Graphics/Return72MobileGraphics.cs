using UnityEngine;
using UnityEngine.Rendering;

namespace RETURN72.Core
{
    /// <summary>
    /// Quản lý khởi tạo đồ họa Mobile (60 FPS, chống tắt màn hình) và cấp phát Material URP an toàn
    /// từ Assets/Resources/RETURN72Materials để TUYỆT ĐỐI KHÔNG bị Shader Stripping (màu hồng / kính trắng đục)
    /// khi build sang iOS (Metal) và Android (Vulkan / OpenGLES3).
    /// </summary>
    public static class Return72MobileGraphics
    {
        private static Material cachedLitTemplate;
        private static Material cachedUnlitOpaqueTemplate;
        private static Material cachedUnlitTransparentTemplate;
        private static Material cachedGlassTemplate;
        private static Material cachedGlassEdgeTemplate;
        private static Material cachedSpriteTemplate;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void InitializeMobileGraphicsRuntime()
        {
            // Khóa 60 FPS mượt mà trên iPhone / Android (mặc định iOS khóa ở 30 FPS nếu không đặt)
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            // Đảm bảo biến dạng khung xương 4 xương/đỉnh cho toàn bộ bộ đội 1972 & sinh viên Rigify
            if (QualitySettings.skinWeights < SkinWeights.FourBones)
            {
                QualitySettings.skinWeights = SkinWeights.FourBones;
            }
        }

        public static Shader FindSafeUrpLitShader()
        {
            var tpl = LoadLitTemplate();
            if (tpl != null && tpl.shader != null) return tpl.shader;
            return Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default");
        }

        public static Shader FindSafeUrpUnlitShader()
        {
            var tpl = LoadUnlitOpaqueTemplate();
            if (tpl != null && tpl.shader != null) return tpl.shader;
            return Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default")
                ?? FindSafeUrpLitShader();
        }

        public static Material CreateLitMaterial(string name, Color color, float smoothness = 0.2f, float metallic = 0f, Texture2D mainTex = null)
        {
            var tpl = LoadLitTemplate();
            Material mat = tpl != null ? new Material(tpl) : new Material(FindSafeUrpLitShader());
            mat.name = name;
            ApplyColor(mat, color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mainTex != null)
            {
                mat.mainTexture = mainTex;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
            }
            mat.enableInstancing = true;
            return mat;
        }

        public static Material CreateUnlitMaterial(string name, Color color, Texture2D mainTex = null)
        {
            var tpl = LoadUnlitOpaqueTemplate();
            Material mat = tpl != null ? new Material(tpl) : new Material(FindSafeUrpUnlitShader());
            mat.name = name;
            ApplyColor(mat, color);
            if (mainTex != null)
            {
                mat.mainTexture = mainTex;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
            }
            return mat;
        }

        public static Material CreateUnlitTransparentMaterial(string name, Color color, Texture2D mainTex = null)
        {
            var tpl = LoadUnlitTransparentTemplate();
            Material mat;
            if (tpl != null)
            {
                mat = new Material(tpl);
            }
            else
            {
                var sh = Shader.Find("Sprites/Default") ?? FindSafeUrpUnlitShader();
                mat = new Material(sh);
                ConfigureUrpTransparent(mat);
            }
            mat.name = name;
            ApplyColor(mat, color);
            if (mainTex != null)
            {
                mat.mainTexture = mainTex;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
            }
            return mat;
        }

        public static Material CreateGlassMaterial(bool isEdgeTrim = false)
        {
            Material tpl = isEdgeTrim ? LoadGlassEdgeTemplate() : LoadGlassTemplate();
            Material mat;
            Color glassCol = isEdgeTrim
                ? new Color(0.16f, 0.38f, 0.36f, 0.68f)
                : new Color(0.80f, 0.96f, 0.95f, 0.14f);

            if (tpl != null)
            {
                mat = new Material(tpl);
            }
            else
            {
                mat = new Material(FindSafeUrpLitShader());
                ConfigureUrpTransparent(mat);
            }

            mat.name = isEdgeTrim ? "M_Runtime_GlassEdge" : "M_Runtime_GlassClear";
            ApplyColor(mat, glassCol);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", isEdgeTrim ? 0.85f : 0.96f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.05f);
            mat.renderQueue = (int)RenderQueue.Transparent;
            return mat;
        }

        public static Material CreateSpriteMaterial(string name, Color color, Texture2D tex = null)
        {
            var tpl = LoadSpriteTemplate();
            Material mat = tpl != null
                ? new Material(tpl)
                : new Material(Shader.Find("Sprites/Default") ?? FindSafeUrpUnlitShader());
            mat.name = name;
            ApplyColor(mat, color);
            if (tex != null)
            {
                mat.mainTexture = tex;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            }
            return mat;
        }

        public static void ConfigureUrpTransparent(Material mat)
        {
            if (mat == null) return;
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_SrcBlendAlpha")) mat.SetInt("_SrcBlendAlpha", (int)BlendMode.One);
            if (mat.HasProperty("_DstBlendAlpha")) mat.SetInt("_DstBlendAlpha", (int)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
        }

        public static void ApplyColor(Material mat, Color color)
        {
            if (mat == null) return;
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("baseColorFactor")) mat.SetColor("baseColorFactor", color);
        }

        private static Material LoadLitTemplate()
        {
            if (cachedLitTemplate == null)
            {
                cachedLitTemplate = Resources.Load<Material>("RETURN72Materials/M_URP_LitOpaque")
                    ?? Resources.Load<Material>("RETURN72Materials/M_GB_Wall");
            }
            return cachedLitTemplate;
        }

        private static Material LoadUnlitOpaqueTemplate()
        {
            if (cachedUnlitOpaqueTemplate == null)
            {
                cachedUnlitOpaqueTemplate = Resources.Load<Material>("RETURN72Materials/M_URP_UnlitOpaque");
            }
            return cachedUnlitOpaqueTemplate;
        }

        private static Material LoadUnlitTransparentTemplate()
        {
            if (cachedUnlitTransparentTemplate == null)
            {
                cachedUnlitTransparentTemplate = Resources.Load<Material>("RETURN72Materials/M_URP_UnlitTransparent");
            }
            return cachedUnlitTransparentTemplate;
        }

        private static Material LoadGlassTemplate()
        {
            if (cachedGlassTemplate == null)
            {
                cachedGlassTemplate = Resources.Load<Material>("RETURN72Materials/M_URP_GlassTransparent");
            }
            return cachedGlassTemplate;
        }

        private static Material LoadGlassEdgeTemplate()
        {
            if (cachedGlassEdgeTemplate == null)
            {
                cachedGlassEdgeTemplate = Resources.Load<Material>("RETURN72Materials/M_URP_GlassEdge");
            }
            return cachedGlassEdgeTemplate;
        }

        private static Material LoadSpriteTemplate()
        {
            if (cachedSpriteTemplate == null)
            {
                cachedSpriteTemplate = Resources.Load<Material>("RETURN72Materials/M_Sprite_Default");
            }
            return cachedSpriteTemplate;
        }
    }
}
