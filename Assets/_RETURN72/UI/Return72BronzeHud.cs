using UnityEngine;

namespace RETURN72.UI
{
    /// <summary>
    /// Bộ giao diện "đồng cổ" cho HUD 1972: tấm thép tối viền đồng hai lớp + đinh tán, nẹp góc vàng,
    /// nút tròn vành đồng, la bàn. Ảnh vẽ thủ tục (không cần file), co giãn 9 mảnh qua GUIStyle.border.
    ///
    /// Lưu ý màu: dự án ở Linear color space và IMGUI ở đây ghi màu như giá trị tuyến tính (đo được:
    /// GUI.color 0.1 hiện thành 0.35). Mọi màu của bộ này đi qua G() để hiện đúng sắc đã chọn.
    /// </summary>
    public static class Return72BronzeHud
    {
        /// <summary>Màu thiết kế (sRGB) -> giá trị đưa vào IMGUI để hiện đúng màu đó.</summary>
        public static Color G(Color c) => new Color(Mathf.GammaToLinearSpace(c.r), Mathf.GammaToLinearSpace(c.g), Mathf.GammaToLinearSpace(c.b), c.a);
        public static Color G(float r, float g, float b, float a = 1f) => G(new Color(r, g, b, a));

        // Bảng màu (sRGB)
        public static readonly Color Gold = new Color(0.86f, 0.72f, 0.42f);
        public static readonly Color GoldBright = new Color(0.98f, 0.86f, 0.55f);
        public static readonly Color Cream = new Color(0.93f, 0.89f, 0.78f);
        public static readonly Color TextDim = new Color(0.80f, 0.77f, 0.68f);

        private static GUIStyle plate, plateLight, bar, barFill;
        private static Texture2D ringTex, ringHiTex, ringFireTex, compassTex, knobTex, bracketTex, dotTex;

        /// <summary>Tấm bảng chính (khung trạng thái, thanh công cụ, khung thoại).</summary>
        public static void Plate(Rect r, float alpha = 1f) => DrawStyle(ref plate, r, alpha, () => MakePlate(96, 0.93f, true));
        /// <summary>Tấm nhỏ cho nút chữ (Kỷ vật, Tạm dừng, ?).</summary>
        public static void Button(Rect r, bool hot = false) => DrawStyle(ref plateLight, r, 1f, () => MakePlate(48, 0.96f, false), hot);

        private static void DrawStyle(ref GUIStyle st, Rect r, float alpha, System.Func<Texture2D> make, bool hot = false)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (st == null)
            {
                var t = make();
                int b = t.width / 3;
                st = new GUIStyle { normal = { background = t }, border = new RectOffset(b, b, b, b) };
            }
            var prev = GUI.color;
            GUI.color = hot ? new Color(1.25f, 1.15f, 0.9f, alpha) : new Color(1f, 1f, 1f, alpha);
            st.Draw(r, false, false, false, false);
            GUI.color = prev;
        }

        /// <summary>Thanh chia đoạn kiểu đồng hồ quân dụng (sinh lực, sức người).</summary>
        public static void SegmentBar(Rect r, float ratio, Color fill, int segments = 5)
        {
            if (Event.current.type != EventType.Repaint) return;
            var prev = GUI.color;
            GUI.color = G(0.05f, 0.05f, 0.04f, 0.9f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = G(Gold.r * 0.55f, Gold.g * 0.55f, Gold.b * 0.55f, 0.9f);
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, 1f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(r.x, r.yMax - 1f, r.width, 1f), Texture2D.whiteTexture);
            float gap = 3f, inner = r.width - 4f;
            float segW = (inner - gap * (segments - 1)) / segments;
            float filled = Mathf.Clamp01(ratio) * segments;
            for (int i = 0; i < segments; i++)
            {
                float f = Mathf.Clamp01(filled - i);
                if (f <= 0f) break;
                float x = r.x + 2f + i * (segW + gap);
                GUI.color = G(fill);
                GUI.DrawTexture(new Rect(x, r.y + 2f, segW * f, r.height - 4f), Texture2D.whiteTexture);
                GUI.color = G(1f, 1f, 1f, 0.18f);
                GUI.DrawTexture(new Rect(x, r.y + 2f, segW * f, 1.5f), Texture2D.whiteTexture);
            }
            GUI.color = prev;
        }

        /// <summary>Nút tròn vành đồng (điều khiển cảm ứng). kind: 0 thường, 1 đang bật/có tương tác, 2 nút bắn.</summary>
        public static void Ring(Rect r, int kind = 0)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (ringTex == null)
            {
                ringTex = MakeRing(192, new Color(0.10f, 0.11f, 0.09f, 0.82f), new Color(0.72f, 0.58f, 0.32f));
                ringHiTex = MakeRing(192, new Color(0.30f, 0.23f, 0.10f, 0.90f), new Color(0.98f, 0.84f, 0.48f));
                ringFireTex = MakeRing(192, new Color(0.34f, 0.12f, 0.08f, 0.90f), new Color(0.90f, 0.70f, 0.38f));
            }
            var prev = GUI.color; GUI.color = Color.white;
            GUI.DrawTexture(r, kind == 1 ? ringHiTex : kind == 2 ? ringFireTex : ringTex);
            GUI.color = prev;
        }

        /// <summary>Núm joystick bằng đồng.</summary>
        public static void Knob(Rect r)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (knobTex == null) knobTex = MakeKnob(128);
            var prev = GUI.color; GUI.color = Color.white;
            GUI.DrawTexture(r, knobTex);
            GUI.color = prev;
        }

        /// <summary>Mặt la bàn tròn (vạch chia + vành đồng). Chữ N/E/S/W vẽ riêng để xoay theo hướng nhìn.</summary>
        public static void CompassFace(Rect r)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (compassTex == null) compassTex = MakeCompass(256);
            var prev = GUI.color; GUI.color = Color.white;
            GUI.DrawTexture(r, compassTex);
            GUI.color = prev;
        }

        /// <summary>Chấm tròn mềm (đánh dấu trên la bàn).</summary>
        public static void Dot(Vector2 c, float radius, Color col)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (dotTex == null) dotTex = MakeDot(32);
            var prev = GUI.color; GUI.color = G(col);
            GUI.DrawTexture(new Rect(c.x - radius, c.y - radius, radius * 2f, radius * 2f), dotTex);
            GUI.color = prev;
        }

        /// <summary>Nẹp góc chữ L màu vàng ở bốn góc khung (khung thoại).</summary>
        public static void CornerBrackets(Rect r, float len = 16f, float inset = 6f)
        {
            if (Event.current.type != EventType.Repaint) return;
            var prev = GUI.color; GUI.color = G(Gold.r, Gold.g, Gold.b, 0.95f);
            var w = Texture2D.whiteTexture; float t = 2f;
            float l = r.x + inset, rt = r.xMax - inset, tp = r.y + inset, bt = r.yMax - inset;
            GUI.DrawTexture(new Rect(l, tp, len, t), w); GUI.DrawTexture(new Rect(l, tp, t, len), w);
            GUI.DrawTexture(new Rect(rt - len, tp, len, t), w); GUI.DrawTexture(new Rect(rt - t, tp, t, len), w);
            GUI.DrawTexture(new Rect(l, bt - t, len, t), w); GUI.DrawTexture(new Rect(l, bt - len, t, len), w);
            GUI.DrawTexture(new Rect(rt - len, bt - t, len, t), w); GUI.DrawTexture(new Rect(rt - t, bt - len, t, len), w);
            GUI.color = prev;
        }

        /// <summary>Đường kẻ vàng mảnh mờ hai đầu (dưới tiêu đề).</summary>
        public static void Rule(Rect r)
        {
            if (Event.current.type != EventType.Repaint) return;
            var prev = GUI.color; var w = Texture2D.whiteTexture;
            int n = 24;
            for (int i = 0; i < n; i++)
            {
                float u = (i + 0.5f) / n;
                float a = Mathf.Clamp01(Mathf.Min(u, 1f - u) * 6f) * 0.8f;
                GUI.color = G(Gold.r, Gold.g, Gold.b, a);
                GUI.DrawTexture(new Rect(r.x + r.width * i / n, r.y, r.width / n + 0.5f, r.height), w);
            }
            GUI.color = prev;
        }

        // ------------------------------------------------------------------ ảnh thủ tục (lưu sẵn màu đã chỉnh G)

        private static Texture2D NewTex(int w, int h) =>
            new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };

        private static float Hash(int x, int y) { unchecked { int n = x * 374761393 + y * 668265263; n = (n ^ (n >> 13)) * 1274126177; return ((n ^ (n >> 16)) & 0xffff) / 65535f; } }

        /// <summary>Tấm thép ô-liu đen, viền ngoài đồng sẫm, chỉ vàng bên trong, đinh tán ở góc.</summary>
        private static Texture2D MakePlate(int size, float alpha, bool rivets)
        {
            var t = NewTex(size, size); var px = new Color[size * size];
            float s = size - 1;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float v = y / s;
                    // nền: trên sáng hơn chút, hạt nhiễu nhẹ
                    Color c = Color.Lerp(new Color(0.07f, 0.075f, 0.06f), new Color(0.13f, 0.135f, 0.11f), v);
                    float nz = (Hash(x, y) - 0.5f) * 0.025f; c.r += nz; c.g += nz; c.b += nz;
                    c.a = alpha;
                    int d = Mathf.Min(Mathf.Min(x, y), Mathf.Min(size - 1 - x, size - 1 - y));
                    if (d < 3)
                    {
                        // viền đồng ngoài có vát: cạnh trên/trái sáng, dưới/phải tối
                        float lit = (x < 3 || y > size - 4) ? 1.0f : 0.62f;
                        c = new Color(0.46f * lit, 0.37f * lit, 0.22f * lit, 1f);
                        if (d == 0) c = new Color(0.10f, 0.08f, 0.05f, 1f);
                    }
                    else if (d == 5)
                        c = Color.Lerp(c, new Color(Gold.r, Gold.g, Gold.b, 1f), 0.85f);
                    else if (d == 4 || d == 6)
                        c = Color.Lerp(c, new Color(0.02f, 0.02f, 0.015f, 1f), 0.5f);
                    if (rivets)
                    {
                        float rr = 2.6f, off = 11f;
                        foreach (var p in new[] { new Vector2(off, off), new Vector2(s - off, off), new Vector2(off, s - off), new Vector2(s - off, s - off) })
                        {
                            float dist = Vector2.Distance(new Vector2(x, y), p);
                            if (dist < rr + 0.8f)
                            {
                                float k = Mathf.Clamp01(rr + 0.8f - dist);
                                float hl = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(x, y), p + new Vector2(-0.9f, 0.9f)) / rr);
                                var rv = Color.Lerp(new Color(0.30f, 0.24f, 0.14f, 1f), new Color(0.95f, 0.82f, 0.55f, 1f), hl);
                                c = Color.Lerp(c, rv, k);
                            }
                        }
                    }
                    px[y * size + x] = G(c);
                }
            t.SetPixels(px); t.Apply(); return t;
        }

        /// <summary>Nút tròn: lòng tối có độ cầu, vành đồng dày có vát sáng trên-trái, chỉ tối bên trong.</summary>
        private static Texture2D MakeRing(int size, Color core, Color rim)
        {
            var t = NewTex(size, size); var px = new Color[size * size];
            float h = (size - 1) * 0.5f, rMax = h - 1.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - h) / rMax, ny = (y - h) / rMax, r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r > 1f) { px[y * size + x] = Color.clear; continue; }
                    float aa = Mathf.Clamp01((1f - r) * rMax);
                    float z = Mathf.Sqrt(Mathf.Max(0f, 1f - r * r));
                    Color c = Color.Lerp(core * 0.75f, core * 1.25f, z); c.a = core.a;
                    if (r > 0.80f)
                    {
                        // vành: chiếu sáng theo hướng trên-trái
                        float lit = 0.62f + 0.38f * Mathf.Clamp((-nx + ny) / Mathf.Max(0.001f, r) * 0.7071f, -1f, 1f);
                        float bevel = 1f - Mathf.Abs((r - 0.90f) / 0.10f);
                        c = new Color(rim.r * lit * (0.75f + 0.25f * bevel), rim.g * lit * (0.75f + 0.25f * bevel), rim.b * lit * (0.75f + 0.25f * bevel), 1f);
                        if (r > 0.985f || r < 0.815f) c = Color.Lerp(c, new Color(0.08f, 0.06f, 0.03f, 1f), 0.6f);
                    }
                    else if (r > 0.765f) c = new Color(0.04f, 0.035f, 0.025f, 0.95f);
                    // vạch chia nhỏ trên vành
                    float ang = Mathf.Atan2(ny, nx) * Mathf.Rad2Deg;
                    if (r > 0.86f && r < 0.95f && Mathf.Abs(Mathf.DeltaAngle(ang, Mathf.Round(ang / 30f) * 30f)) < 1.6f)
                        c = Color.Lerp(c, new Color(0.10f, 0.08f, 0.04f, 1f), 0.55f);
                    c.a *= aa;
                    px[y * size + x] = G(c);
                }
            t.SetPixels(px); t.Apply(); return t;
        }

        private static Texture2D MakeKnob(int size)
        {
            var t = NewTex(size, size); var px = new Color[size * size];
            float h = (size - 1) * 0.5f, rMax = h - 1.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - h) / rMax, ny = (y - h) / rMax, r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r > 1f) { px[y * size + x] = Color.clear; continue; }
                    float aa = Mathf.Clamp01((1f - r) * rMax);
                    float z = Mathf.Sqrt(Mathf.Max(0f, 1f - r * r));
                    float lit = Mathf.Clamp01(0.35f + 0.55f * z + 0.25f * (-nx + ny) * 0.7f);
                    Color c = new Color(0.20f + 0.32f * lit, 0.20f + 0.27f * lit, 0.15f + 0.17f * lit, 0.97f);
                    if (r > 0.88f) c = Color.Lerp(c, new Color(0.62f, 0.50f, 0.28f, 1f), 0.8f);
                    // gân chữ thập chống trượt
                    if ((Mathf.Abs(nx) < 0.05f || Mathf.Abs(ny) < 0.05f) && r < 0.5f) c = Color.Lerp(c, new Color(0.12f, 0.11f, 0.08f, 1f), 0.6f);
                    c.a *= aa;
                    px[y * size + x] = G(c);
                }
            t.SetPixels(px); t.Apply(); return t;
        }

        private static Texture2D MakeCompass(int size)
        {
            var t = NewTex(size, size); var px = new Color[size * size];
            float h = (size - 1) * 0.5f, rMax = h - 1.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - h) / rMax, ny = (y - h) / rMax, r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r > 1f) { px[y * size + x] = Color.clear; continue; }
                    float aa = Mathf.Clamp01((1f - r) * rMax);
                    float ang = Mathf.Atan2(ny, nx) * Mathf.Rad2Deg;
                    Color c = Color.Lerp(new Color(0.10f, 0.12f, 0.10f, 0.92f), new Color(0.05f, 0.06f, 0.05f, 0.92f), r);
                    // lưới radar: vòng đồng tâm + hai trục
                    if (Mathf.Abs(r - 0.33f) < 0.006f || Mathf.Abs(r - 0.60f) < 0.006f) c = Color.Lerp(c, new Color(0.55f, 0.48f, 0.32f, 1f), 0.45f);
                    if ((Mathf.Abs(nx) < 0.005f || Mathf.Abs(ny) < 0.005f) && r < 0.86f) c = Color.Lerp(c, new Color(0.55f, 0.48f, 0.32f, 1f), 0.35f);
                    if (r > 0.86f)
                    {
                        float lit = 0.65f + 0.35f * Mathf.Clamp((-nx + ny) / Mathf.Max(0.001f, r) * 0.7071f, -1f, 1f);
                        c = new Color(0.68f * lit, 0.55f * lit, 0.31f * lit, 1f);
                        if (r > 0.985f || r < 0.875f) c = Color.Lerp(c, new Color(0.08f, 0.06f, 0.03f, 1f), 0.6f);
                    }
                    else if (r > 0.74f)
                    {
                        // vạch chia độ: dài mỗi 30°, ngắn mỗi 10°
                        float d10 = Mathf.Abs(Mathf.DeltaAngle(ang, Mathf.Round(ang / 10f) * 10f));
                        float d30 = Mathf.Abs(Mathf.DeltaAngle(ang, Mathf.Round(ang / 30f) * 30f));
                        if ((d30 < 1.1f && r > 0.76f) || (d10 < 0.8f && r > 0.80f)) c = new Color(0.86f, 0.76f, 0.52f, 1f);
                    }
                    c.a *= aa;
                    px[y * size + x] = G(c);
                }
            t.SetPixels(px); t.Apply(); return t;
        }

        private static Texture2D MakeDot(int size)
        {
            var t = NewTex(size, size); var px = new Color[size * size];
            float h = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float r = Vector2.Distance(new Vector2(x, y), new Vector2(h, h)) / h;
                    px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01((1f - r) * h * 0.6f));
                }
            t.SetPixels(px); t.Apply(); return t;
        }
    }
}
