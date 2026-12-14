using UnityEngine;

namespace RETURN72.World
{
    /// <summary>
    /// Bầu không khí 1972 (theo ảnh mẫu tác giả gửi 08/12): chiều tà khói lửa — mặt trời thấp màu cam đồng,
    /// sương khói nâu hổ phách, ánh sáng môi trường ấm. Dùng chung cho mọi lối vào 1972 để hai nơi không lệch nhau.
    /// </summary>
    public static class War1972DuskAtmosphere
    {
        public static readonly Color Fog = new Color(0.34f, 0.25f, 0.20f, 1f);
        public static readonly Color Sky = new Color(0.46f, 0.36f, 0.30f, 1f);

        public static void Apply(Camera cam, Light skip = null)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Fog;
            RenderSettings.fogStartDistance = 26f;
            RenderSettings.fogEndDistance = 150f;
            RenderSettings.ambientSkyColor = new Color(0.50f, 0.40f, 0.34f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.38f, 0.28f, 0.22f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.20f, 0.16f, 0.13f, 1f);
            if (cam != null) cam.backgroundColor = Sky;

            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l == skip || l.type != LightType.Directional) continue;
                l.color = new Color(1.0f, 0.70f, 0.45f, 1f);   // nắng chiều đỏ cam qua khói
                l.intensity = 1.05f;
                l.transform.rotation = Quaternion.Euler(16f, -38f, 0f);   // mặt trời thấp: bóng dài, viền sáng ấm
            }
        }
    }
}
