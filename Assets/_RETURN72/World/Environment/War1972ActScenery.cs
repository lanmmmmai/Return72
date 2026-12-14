using System.Collections.Generic;
using RETURN72.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace RETURN72.World
{
    /// <summary>
    /// Checklist H2-07: hầm bị oanh kích — mỗi quả pháo nổ gần, đèn trong hầm chớp rồi tắt một nhịp, bụi đất rơi từ nóc xuống.
    /// Gắn vào một điểm trong hầm (có đèn dầu). ArtilleryBarrageSystem gọi NotifyShellImpact cho mỗi quả nổ.
    /// </summary>
    [DisallowMultipleComponent]
    public class War1972BunkerShakeZone : MonoBehaviour
    {
        private static readonly List<War1972BunkerShakeZone> Zones = new List<War1972BunkerShakeZone>();
        private static Material dustMat;

        private Light[] lights;
        private float[] baseIntensity;
        private ParticleSystem dust;
        private float radius = 3f;
        private float flickerTime;    // > 0: đang chớp / tắt
        private float flickerLength;

        private bool forcedDark;

        /// <summary>Checklist H2-07: tắt hẳn đèn các hầm trong bán kính (oanh kích làm tắt đèn) hoặc thắp lại.</summary>
        public static void SetForcedDark(Vector3 center, float radius, bool dark)
        {
            foreach (var z in Zones)
            {
                if (z == null) continue;
                if (Vector3.Distance(z.transform.position, center) > radius) continue;
                z.forcedDark = dark;
                z.flickerTime = 0f;
                if (z.lights == null) continue;
                for (int i = 0; i < z.lights.Length; i++)
                {
                    if (z.lights[i] != null) z.lights[i].intensity = dark ? 0f : z.baseIntensity[i];
                }
            }
        }

        public static void NotifyShellImpact(Vector3 hitPos)
        {
            for (int i = Zones.Count - 1; i >= 0; i--)
            {
                var z = Zones[i];
                if (z == null) { Zones.RemoveAt(i); continue; }
                if (!z.isActiveAndEnabled) continue;
                float d = Vector3.Distance(new Vector3(hitPos.x, 0f, hitPos.z), new Vector3(z.transform.position.x, 0f, z.transform.position.z));
                if (d < 45f) z.Shake(Mathf.InverseLerp(45f, 6f, d));
            }
        }

        public void Configure(float dustRadius, params Light[] bunkerLights)
        {
            radius = dustRadius;
            lights = bunkerLights;
            baseIntensity = new float[lights.Length];
            for (int i = 0; i < lights.Length; i++) baseIntensity[i] = lights[i] != null ? lights[i].intensity : 0f;
            BuildDust();
        }

        private void OnEnable() { if (!Zones.Contains(this)) Zones.Add(this); }
        private void OnDisable()
        {
            Zones.Remove(this);
            RestoreLights();
            flickerTime = 0f;
        }

        private void Shake(float strength)
        {
            if (dust != null) dust.Emit(Mathf.RoundToInt(Mathf.Lerp(10f, 46f, strength)));
            if (strength > 0.25f && !forcedDark)
            {
                flickerLength = Mathf.Lerp(0.5f, 1.6f, strength);
                flickerTime = flickerLength;
            }
        }

        private void Update()
        {
            if (flickerTime <= 0f || lights == null) return;
            flickerTime -= Time.deltaTime;
            float t = 1f - Mathf.Clamp01(flickerTime / flickerLength);
            // Đầu nhịp: chớp loạn; giữa: tắt hẳn; cuối: le lói rồi cháy lại.
            float k;
            if (t < 0.25f) k = Random.value < 0.5f ? 0.15f : 1.1f;
            else if (t < 0.7f) k = 0f;
            else k = Mathf.Lerp(0.2f, 1f, (t - 0.7f) / 0.3f) * (Random.value < 0.2f ? 0.5f : 1f);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null) lights[i].intensity = baseIntensity[i] * k;
            }
            if (flickerTime <= 0f) RestoreLights();
        }

        private void RestoreLights()
        {
            if (lights == null || forcedDark) return;
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null) lights[i].intensity = baseIntensity[i];
            }
        }

        private void BuildDust()
        {
            if (dust != null) return;
            if (dustMat == null)
            {
                dustMat = Return72MobileGraphics.CreateUnlitTransparentMaterial("M_BunkerDustFall", new Color(0.46f, 0.40f, 0.33f, 0.55f), MakeSoftDot());
            }
            var go = new GameObject("BuiRoiNocHam");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * 2.1f;
            dust = go.AddComponent<ParticleSystem>();
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = dust.main;
            main.loop = true;          // chạy nền với tốc độ phát 0; chỉ Emit khi có tiếng nổ
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.32f);
            main.startColor = new Color(0.50f, 0.44f, 0.36f, 0.55f);
            main.gravityModifier = 0.35f;
            main.maxParticles = 160;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = dust.emission;
            em.rateOverTime = 0f;
            var sh = dust.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(radius * 2f, 0.1f, radius * 2f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = dustMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            dust.Play();
        }

        private static Texture2D MakeSoftDot()
        {
            const int sz = 32;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                float dx = (x - half) / half, dy = (y - half) / half;
                float a = Mathf.Clamp01(1f - (dx * dx + dy * dy));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
            tex.Apply();
            return tex;
        }
    }

    /// <summary>
    /// Bật các vật con chỉ khi tới Hồi minAct (và nếu có, khi thoả điều kiện cờ lưu). Dùng để dàn cảnh riêng từng Hồi
    /// (checklist H3-09) hoặc vật xuất hiện theo lựa chọn (H3-15). Kiểm tra mỗi nửa giây, không tốn khung hình.
    /// </summary>
    [DisallowMultipleComponent]
    public class War1972ActGate : MonoBehaviour
    {
        private int minAct = 1;
        private System.Func<bool> condition;
        private float nextCheck;
        private int lastState = -1;

        public War1972ActGate Configure(int fromAct, System.Func<bool> extraCondition = null)
        {
            minAct = fromAct;
            condition = extraCondition;
            lastState = -1;
            Apply();
            return this;
        }

        private void Update()
        {
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 0.5f;
            Apply();
        }

        private void Apply()
        {
            bool on = (GameManager.Instance == null || GameManager.Instance.CurrentAct >= minAct) && (condition == null || condition());
            int s = on ? 1 : 0;
            if (s == lastState) return;
            lastState = s;
            for (int i = 0; i < transform.childCount; i++) transform.GetChild(i).gameObject.SetActive(on);
        }
    }

    /// <summary>
    /// Checklist H3-01: mưa lũ, nước dâng trong hào và hố bom từ Hồi 3. Mặt nước dâng chậm từ dưới đất lên rồi dừng,
    /// về hiện tại hoặc trước Hồi 3 thì rút hẳn.
    /// </summary>
    [DisallowMultipleComponent]
    public class War1972RisingWater : MonoBehaviour
    {
        private static readonly List<War1972RisingWater> All = new List<War1972RisingWater>();

        /// <summary>Checklist H3-02 (tát nước): hạ mực nước mọi hố một phần; nước lại dâng dần sau đó.</summary>
        public static void BailAll(float fraction)
        {
            foreach (var w in All) if (w != null) w.level = Mathf.Max(0.02f, w.level * (1f - Mathf.Clamp01(fraction)));
        }

        private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        private void OnDisable() { All.Remove(this); }

        private float lowY;
        private float highY;
        private float riseSeconds = 90f;
        private int fromAct = 3;
        private float level;   // 0..1

        public void Configure(float groundY, float riseHeight, float secondsToFull, int minAct)
        {
            lowY = groundY - 0.25f;
            highY = groundY + riseHeight;
            riseSeconds = Mathf.Max(5f, secondsToFull);
            fromAct = minAct;
            Place();
        }

        private void Update()
        {
            bool flooding = GameManager.Instance != null &&
                            GameManager.Instance.CurrentEra == TimelineEra.War1972 &&
                            GameManager.Instance.CurrentAct >= fromAct;
            level = flooding ? Mathf.MoveTowards(level, 1f, Time.deltaTime / riseSeconds) : 0f;
            Place();
        }

        private Renderer rend;

        private void Place()
        {
            if (rend == null) rend = GetComponent<Renderer>();
            if (rend != null) rend.enabled = level > 0.001f;   // chưa ngập thì ẩn hẳn, không lộ dưới nền
            var p = transform.position;
            // Dâng nhanh lúc đầu, chậm dần khi gần đầy.
            float eased = 1f - (1f - level) * (1f - level);
            p.y = Mathf.Lerp(lowY, highY, eased);
            transform.position = p;
        }
    }
}
