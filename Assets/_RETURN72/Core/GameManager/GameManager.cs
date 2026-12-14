using UnityEngine;

namespace RETURN72.Core
{
    /// <summary>
    /// Quản lý trạng thái cấp cao (Boot, Menu, Playing, Cutscene, Paused), dòng thời gian (2020s / 1972),
    /// Hồi 1–4 và cấu hình người chơi (chất lượng đồ họa, độ nhạy camera, âm lượng, phụ đề).
    /// Tự tạo GameObject riêng để không bao giờ gây lỗi Duplicate Components của Odin Validator.
    /// </summary>
    [DisallowMultipleComponent]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        public GameState State { get; private set; } = GameState.Boot;
        public TimelineEra CurrentEra { get; private set; } = TimelineEra.Present2020s;
        public int CurrentAct { get; private set; } = 1;

        // Cài đặt người chơi (lưu vào PlayerPrefs)
        public int GraphicsQualityLevel { get; private set; } = 2; // 0: Thấp, 1: Trung bình, 2: Cao
        public float CameraSensitivity { get; private set; } = 1.0f;
        public float MusicVolume { get; private set; } = 0.65f;
        public float SfxVolume { get; private set; } = 0.85f;
        public float VoiceVolume { get; private set; } = 0.95f;
        public bool SubtitlesEnabled { get; private set; } = true;

        public bool IsAct4MinimalHud => CurrentAct >= 4;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void EnsureBootstrapped()
        {
            if (Instance != null) return;
            var go = new GameObject("RETURN72_GameManager");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<GameManager>();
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
            LoadUserSettings();
            SyncFromSaveData();
        }

        public void SyncFromSaveData()
        {
            var data = SaveService.Instance.Data;
            CurrentEra = data.timelineEra == 1 ? TimelineEra.War1972 : TimelineEra.Present2020s;
            CurrentAct = Mathf.Clamp(data.currentAct, 1, 4);
        }

        public void SetState(GameState newState)
        {
            if (State == newState) return;
            GameState prev = State;
            State = newState;
            Time.timeScale = (newState == GameState.Paused) ? 0f : 1f;
            EventBus.Publish(new GameStateChangedEvent { Previous = prev, Current = newState });
        }

        public void SetTimelineEra(TimelineEra era, bool instant = false)
        {
            CurrentEra = era;
            if (State == GameState.Playing)
            {
                SaveService.Instance.Data.timelineEra = (era == TimelineEra.War1972) ? 1 : 0;
            }
            EventBus.Publish(new TimelineChangedEvent { Era = era, IsInstant = instant });
        }

        public void SetAct(int actNumber)
        {
            int clamped = Mathf.Clamp(actNumber, 1, 4);
            CurrentAct = clamped;
            SaveService.Instance.Data.currentAct = clamped;
            EventBus.Publish(new ActChangedEvent { ActNumber = clamped });
        }

        public void LoadUserSettings()
        {
            GraphicsQualityLevel = PlayerPrefs.GetInt("R72_Quality", 2);
            CameraSensitivity = PlayerPrefs.GetFloat("R72_CamSens", 1.0f);
            MusicVolume = PlayerPrefs.GetFloat("R72_VolMusic", 0.65f);
            SfxVolume = PlayerPrefs.GetFloat("R72_VolSfx", 0.85f);
            VoiceVolume = PlayerPrefs.GetFloat("R72_VolVoice", 0.95f);
            SubtitlesEnabled = PlayerPrefs.GetInt("R72_Subtitles", 1) == 1;
            ApplyGraphicsQuality(GraphicsQualityLevel, publish: false);
        }

        public void UpdateSettings(int quality, float camSens, float musicVol, float sfxVol, float voiceVol, bool subtitles)
        {
            GraphicsQualityLevel = Mathf.Clamp(quality, 0, 2);
            CameraSensitivity = Mathf.Clamp(camSens, 0.25f, 2.5f);
            MusicVolume = Mathf.Clamp01(musicVol);
            SfxVolume = Mathf.Clamp01(sfxVol);
            VoiceVolume = Mathf.Clamp01(voiceVol);
            SubtitlesEnabled = subtitles;

            PlayerPrefs.SetInt("R72_Quality", GraphicsQualityLevel);
            PlayerPrefs.SetFloat("R72_CamSens", CameraSensitivity);
            PlayerPrefs.SetFloat("R72_VolMusic", MusicVolume);
            PlayerPrefs.SetFloat("R72_VolSfx", SfxVolume);
            PlayerPrefs.SetFloat("R72_VolVoice", VoiceVolume);
            PlayerPrefs.SetInt("R72_Subtitles", SubtitlesEnabled ? 1 : 0);
            PlayerPrefs.Save();

            ApplyGraphicsQuality(GraphicsQualityLevel, publish: true);
        }

        private void ApplyGraphicsQuality(int level, bool publish)
        {
            var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if (urp != null)
            {
                if (level == 0)
                {
                    urp.renderScale = 0.75f;
                    urp.shadowDistance = 26f;
                    urp.msaaSampleCount = 1;
                }
                else if (level == 1)
                {
                    urp.renderScale = 0.88f;
                    urp.shadowDistance = 38f;
                    urp.msaaSampleCount = 2;
                }
                else
                {
                    urp.renderScale = 1.0f;
                    urp.shadowDistance = 50f;
                    urp.msaaSampleCount = 2;
                }
            }

            if (publish)
            {
                EventBus.Publish(new SettingsChangedEvent
                {
                    QualityLevel = GraphicsQualityLevel,
                    CameraSensitivity = CameraSensitivity,
                    MusicVolume = MusicVolume,
                    SfxVolume = SfxVolume,
                    VoiceVolume = VoiceVolume,
                    SubtitlesEnabled = SubtitlesEnabled
                });
            }
        }
    }
}
