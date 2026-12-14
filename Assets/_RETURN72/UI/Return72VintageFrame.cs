using System;
using UnityEngine;

namespace RETURN72.UI
{
    /// <summary>
    /// Bộ khung giao diện quân sự - lịch sử viền đồng cổ & đinh tán dùng chung cho toàn bộ bảng UI của RETURN 72
    /// (Bảng Kỷ vật, Tạm dừng, Cài đặt, Thư Thành cổ, Đồng đội, Nhật ký, Chọn trận, Hướng dẫn).
    /// </summary>
    public static class Return72VintageFrame
    {
        private static Texture2D panelBgTex;
        private static Texture2D innerFrameTex;
        private static Texture2D goldActiveTex;
        private static Texture2D darkBtnTex;
        private static Texture2D crimsonCloseTex;
        private static Texture2D footerBtnTex;

        public static Texture2D PanelBgTex { get { EnsureTextures(); return panelBgTex; } }
        public static Texture2D InnerFrameTex { get { EnsureTextures(); return innerFrameTex; } }
        public static Texture2D GoldActiveTex { get { EnsureTextures(); return goldActiveTex; } }
        public static Texture2D DarkBtnTex { get { EnsureTextures(); return darkBtnTex; } }
        public static Texture2D CrimsonCloseTex { get { EnsureTextures(); return crimsonCloseTex; } }
        public static Texture2D FooterBtnTex { get { EnsureTextures(); return footerBtnTex; } }

        private static void EnsureTextures()
        {
            if (panelBgTex != null) return;

            panelBgTex = BuildVintagePanelTex(256, 160,
                topCol: new Color(0.16f, 0.17f, 0.14f, 0.97f),
                botCol: new Color(0.10f, 0.11f, 0.09f, 0.98f),
                outerBorder: new Color(0.36f, 0.34f, 0.28f, 1f),
                innerGold: new Color(0.68f, 0.56f, 0.33f, 0.92f),
                withRivets: true);

            innerFrameTex = BuildVintagePanelTex(128, 96,
                topCol: new Color(0.14f, 0.15f, 0.12f, 0.92f),
                botCol: new Color(0.10f, 0.11f, 0.09f, 0.95f),
                outerBorder: new Color(0.34f, 0.31f, 0.25f, 0.95f),
                innerGold: new Color(0.56f, 0.46f, 0.28f, 0.72f),
                withRivets: false);

            goldActiveTex = BuildVintagePanelTex(128, 48,
                topCol: new Color(0.58f, 0.45f, 0.21f, 0.98f),
                botCol: new Color(0.38f, 0.29f, 0.13f, 0.98f),
                outerBorder: new Color(0.86f, 0.72f, 0.40f, 1f),
                innerGold: new Color(0.94f, 0.80f, 0.48f, 0.85f),
                withRivets: false);

            darkBtnTex = BuildVintagePanelTex(128, 48,
                topCol: new Color(0.22f, 0.24f, 0.21f, 0.95f),
                botCol: new Color(0.15f, 0.16f, 0.14f, 0.97f),
                outerBorder: new Color(0.42f, 0.39f, 0.31f, 0.95f),
                innerGold: new Color(0.56f, 0.48f, 0.32f, 0.55f),
                withRivets: false);

            crimsonCloseTex = BuildVintagePanelTex(40, 40,
                topCol: new Color(0.64f, 0.22f, 0.16f, 0.98f),
                botCol: new Color(0.42f, 0.12f, 0.09f, 0.98f),
                outerBorder: new Color(0.76f, 0.62f, 0.36f, 1f),
                innerGold: new Color(0.90f, 0.74f, 0.44f, 0.75f),
                withRivets: false);

            footerBtnTex = BuildVintagePanelTex(160, 48,
                topCol: new Color(0.24f, 0.26f, 0.22f, 0.98f),
                botCol: new Color(0.16f, 0.18f, 0.14f, 0.98f),
                outerBorder: new Color(0.62f, 0.38f, 0.24f, 0.98f),
                innerGold: new Color(0.76f, 0.62f, 0.36f, 0.88f),
                withRivets: false);
        }

        private static Texture2D BuildVintagePanelTex(int w, int h, Color topCol, Color botCol, Color outerBorder, Color innerGold, bool withRivets)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float t = y / (float)Mathf.Max(1, h - 1);
                Color grad = Color.Lerp(botCol, topCol, t);
                for (int x = 0; x < w; x++)
                {
                    // Vân sần kim loại/giấy quân sự nhẹ
                    float grain = (Mathf.PerlinNoise(x * 0.11f, y * 0.11f) - 0.5f) * 0.035f;
                    Color c = new Color(
                        Mathf.Clamp01(grad.r + grain),
                        Mathf.Clamp01(grad.g + grain),
                        Mathf.Clamp01(grad.b + grain),
                        grad.a);

                    bool isOuter = x < 2 || x >= w - 2 || y < 2 || y >= h - 2;
                    bool isInner = (x == 4 || x == w - 5) && y >= 4 && y <= h - 5
                                || (y == 4 || y == h - 5) && x >= 4 && x <= w - 5;

                    if (isOuter) c = outerBorder;
                    else if (isInner) c = innerGold;

                    if (withRivets)
                    {
                        bool nearCorner =
                            Vector2.Distance(new Vector2(x, y), new Vector2(10f, 10f)) <= 2.3f ||
                            Vector2.Distance(new Vector2(x, y), new Vector2(w - 11f, 10f)) <= 2.3f ||
                            Vector2.Distance(new Vector2(x, y), new Vector2(10f, h - 11f)) <= 2.3f ||
                            Vector2.Distance(new Vector2(x, y), new Vector2(w - 11f, h - 11f)) <= 2.3f;
                        if (nearCorner) c = innerGold;
                    }

                    px[y * w + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        public static void DrawFrameWithHeader(
            Rect rect,
            string title,
            Font vnFont,
            Action onClose,
            out GUIStyle goldBtn,
            out GUIStyle darkBtn,
            out GUIStyle footerBtn)
        {
            EnsureTextures();

            GUI.color = Color.white;
            GUI.DrawTexture(rect, panelBgTex);

            var titleSt = new GUIStyle(GUI.skin.label)
            {
                font = vnFont,
                fontSize = 23,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            titleSt.normal.textColor = new Color(0.95f, 0.85f, 0.56f, 1f);
            GUI.Label(new Rect(rect.x + 56f, rect.y + 12f, rect.width - 112f, 36f), title, titleSt);

            // Đường kẻ vàng mảnh phân tách tiêu đề
            GUI.color = new Color(0.76f, 0.63f, 0.36f, 0.45f);
            GUI.DrawTexture(new Rect(rect.x + 24f, rect.y + 52f, rect.width - 48f, 1.5f), Texture2D.whiteTexture);
            GUI.color = Color.white;

            goldBtn = new GUIStyle(GUI.skin.button)
            {
                font = vnFont,
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            goldBtn.normal.background = goldActiveTex;
            goldBtn.normal.textColor = new Color(0.98f, 0.92f, 0.72f, 1f);
            goldBtn.hover.textColor = Color.white;

            darkBtn = new GUIStyle(goldBtn);
            darkBtn.normal.background = darkBtnTex;
            darkBtn.normal.textColor = new Color(0.88f, 0.88f, 0.84f, 1f);

            footerBtn = new GUIStyle(goldBtn) { fontSize = 16 };
            footerBtn.normal.background = footerBtnTex;
            footerBtn.normal.textColor = new Color(0.96f, 0.86f, 0.58f, 1f);

            var closeSt = new GUIStyle(goldBtn) { fontSize = 17 };
            closeSt.normal.background = crimsonCloseTex;
            closeSt.normal.textColor = new Color(0.98f, 0.94f, 0.88f, 1f);

            if (onClose != null && GUI.Button(new Rect(rect.x + rect.width - 48f, rect.y + 11f, 34f, 34f), "X", closeSt))
            {
                onClose();
            }
        }
    }
}
