using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RETURN72.Core
{
    /// <summary>
    /// Tải scene bất đồng bộ và hiển thị màn hình chuyển cảnh / chuyển thời kỳ (2020s ↔ 1972)
    /// với phông chữ tiếng Việt hiển thị đầy đủ dấu, tôn nghiêm, mượt mà trên iPhone 15 Plus.
    /// </summary>
    [DisallowMultipleComponent]
    public class SceneLoader : MonoBehaviour
    {
        public static SceneLoader Instance { get; private set; }

        private bool isShowingOverlay;
        private float overlayAlpha;
        private float progressValue;
        private string titleText = "";
        private string subtitleText = "";
        private Color backdropColor = new Color(0.05f, 0.05f, 0.06f, 1f);
        private Texture2D trackTex;
        private Texture2D fillTex;
        private Font vietnameseFont;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureInstance()
        {
            if (Instance != null) return;
            var go = new GameObject("RETURN72_SceneLoader");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<SceneLoader>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public void LoadSceneWithScreen(string sceneName, string heading = "ĐANG TẢI THÀNH CỔ QUẢNG TRỊ", string note = "Xin chờ trong giây lát...")
        {
            StartCoroutine(LoadSceneRoutine(sceneName, heading, note));
        }

        public void PlayEraTransitionBanner(string heading, string subtitle, Action midpointCallback, float holdSeconds = 1.4f, bool warmFlash = true, Action onCompleted = null)
        {
            StartCoroutine(EraTransitionRoutine(heading, subtitle, midpointCallback, holdSeconds, warmFlash, onCompleted));
        }

        private IEnumerator LoadSceneRoutine(string sceneName, string heading, string note)
        {
            isShowingOverlay = true;
            backdropColor = new Color(0.05f, 0.05f, 0.06f, 1f);
            titleText = heading;
            subtitleText = note;
            progressValue = 0.05f;

            while (overlayAlpha < 1f)
            {
                overlayAlpha = Mathf.MoveTowards(overlayAlpha, 1f, Time.unscaledDeltaTime * 3.0f);
                yield return null;
            }

            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
            if (op != null)
            {
                while (!op.isDone)
                {
                    progressValue = Mathf.Clamp01(op.progress / 0.9f);
                    yield return null;
                }
            }
            progressValue = 1f;
            yield return new WaitForSecondsRealtime(0.25f);

            while (overlayAlpha > 0f)
            {
                overlayAlpha = Mathf.MoveTowards(overlayAlpha, 0f, Time.unscaledDeltaTime * 2.5f);
                yield return null;
            }
            isShowingOverlay = false;
        }

        private IEnumerator EraTransitionRoutine(string heading, string subtitle, Action midpointCallback, float holdSeconds, bool warmFlash, Action onCompleted = null)
        {
            isShowingOverlay = true;
            titleText = heading;
            subtitleText = subtitle;
            progressValue = -1f;

            // Pha 1: Chớp sáng dội ký ức (trắng ngà ấm khi về 1972, xám sương dịu khi trở lại hiện tại)
            backdropColor = warmFlash ? new Color(0.92f, 0.86f, 0.74f, 1f) : new Color(0.76f, 0.82f, 0.86f, 1f);
            while (overlayAlpha < 1f)
            {
                overlayAlpha = Mathf.MoveTowards(overlayAlpha, 1f, Time.unscaledDeltaTime * 3.2f);
                yield return null;
            }

            midpointCallback?.Invoke();

            // Chuyển sang nền trầm mặc để đọc rõ chữ tiếng Việt
            float tTone = 0f;
            Color darkSolemn = new Color(0.06f, 0.05f, 0.05f, 1f);
            Color startCol = backdropColor;
            while (tTone < 0.35f)
            {
                tTone += Time.unscaledDeltaTime;
                backdropColor = Color.Lerp(startCol, darkSolemn, tTone / 0.35f);
                yield return null;
            }
            backdropColor = darkSolemn;

            float hold = 0f;
            while (hold < holdSeconds)
            {
                hold += Time.unscaledDeltaTime;
                yield return null;
            }

            while (overlayAlpha > 0f)
            {
                overlayAlpha = Mathf.MoveTowards(overlayAlpha, 0f, Time.unscaledDeltaTime * 1.8f);
                yield return null;
            }
            isShowingOverlay = false;
            onCompleted?.Invoke();
        }

        private void EnsureGuiAssets()
        {
            if (trackTex != null) return;
            trackTex = new Texture2D(1, 1);
            trackTex.SetPixel(0, 0, new Color(0.22f, 0.22f, 0.24f, 0.9f));
            trackTex.Apply();

            fillTex = new Texture2D(1, 1);
            fillTex.SetPixel(0, 0, new Color(0.84f, 0.68f, 0.36f, 1f));
            fillTex.Apply();

            vietnameseFont = RETURN72.UI.Return72Fonts.Vietnamese(24);
        }

        private void OnGUI()
        {
            if (!isShowingOverlay || overlayAlpha <= 0.005f) return;
            EnsureGuiAssets();

            int prevDepth = GUI.depth;
            GUI.depth = -1000;

            float s = Mathf.Max(0.45f, Screen.height / 720f);
            Matrix4x4 prevMat = GUI.matrix;
            Color prevCol = GUI.color;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));
            float sw = Screen.width / s;
            float sh = 720f;

            GUI.color = new Color(backdropColor.r, backdropColor.g, backdropColor.b, overlayAlpha);
            GUI.DrawTexture(new Rect(0f, 0f, sw, sh), Texture2D.whiteTexture);

            float textAlpha = overlayAlpha * Mathf.Clamp01(1.3f - backdropColor.r);
            if (textAlpha > 0.05f)
            {
                var hStyle = new GUIStyle(GUI.skin.label)
                {
                    font = vietnameseFont,
                    fontSize = 36,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                hStyle.normal.textColor = new Color(0.94f, 0.84f, 0.60f, textAlpha);
                GUI.Label(new Rect(40f, sh * 0.38f, sw - 80f, 56f), titleText, hStyle);

                var subStyle = new GUIStyle(GUI.skin.label)
                {
                    font = vietnameseFont,
                    fontSize = 20,
                    fontStyle = FontStyle.Italic,
                    alignment = TextAnchor.MiddleCenter,
                    wordWrap = true
                };
                subStyle.normal.textColor = new Color(0.88f, 0.88f, 0.86f, textAlpha * 0.92f);
                GUI.Label(new Rect(80f, sh * 0.48f, sw - 160f, 64f), subtitleText, subStyle);

                if (progressValue >= 0f)
                {
                    float bw = 460f, bh = 8f;
                    float bx = (sw - bw) * 0.5f, by = sh * 0.64f;
                    GUI.color = new Color(1f, 1f, 1f, textAlpha);
                    GUI.DrawTexture(new Rect(bx, by, bw, bh), trackTex);
                    GUI.DrawTexture(new Rect(bx, by, bw * Mathf.Clamp01(progressValue), bh), fillTex);
                }
            }

            GUI.color = prevCol;
            GUI.matrix = prevMat;
            GUI.depth = prevDepth;
        }
    }
}
