using RETURN72.Audio;
using RETURN72.Core;
using UnityEngine;

namespace RETURN72.World
{
    /// <summary>
    /// H3-07 (đã chốt: thêm khối 45–60 giây): chạm MP-04 ở hiện tại không sang 1972 ngay. Trong 50 giây, trước bức tường
    /// chứng tích Góc Đông Bắc, tiếng mưa và chiến trường 1972 vọng dần lên, nhạc hiện tại lặng xuống, màn hình tối lạnh dần —
    /// không thoại, người chơi vẫn đi lại được — rồi mới chạy cutscene vào Hồi 03.
    /// </summary>
    public class Act3MemoryBleed : MonoBehaviour
    {
        public const float Seconds = 50f;
        private static Act3MemoryBleed running;
        private string cutsceneId;
        private float t;

        public static bool IsRunning => running != null;

        public static void Begin(string cutscene)
        {
            if (running != null) return;
            var go = new GameObject("RETURN72_Act3MemoryBleed");
            running = go.AddComponent<Act3MemoryBleed>();
            running.cutsceneId = cutscene;
        }

        private void Update()
        {
            var gm = GameManager.Instance;
            if (gm != null && gm.State == GameState.Paused) return;
            t += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, t / Seconds);
            AudioManager.Instance?.SetMemoryBleed(k);
            if (t < Seconds) return;
            AudioManager.Instance?.SetMemoryBleed(0f);
            RETURN72.Narrative.TimelineCutsceneController.Instance?.PlayNamedCutscene(cutsceneId);
            running = null;
            Destroy(gameObject);
        }

        private void OnGUI()
        {
            float k = Mathf.SmoothStep(0f, 1f, t / Seconds);
            var prev = GUI.color;
            GUI.color = new Color(0.05f, 0.07f, 0.10f, 0.42f * k);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = prev;
        }
    }
}
