using RETURN72.Core;
using RETURN72.Player;
using UnityEngine;

namespace RETURN72.Audio
{
    /// <summary>
    /// Hệ thống âm thanh đa kênh của RETURN 72 (có thanh âm lượng riêng cho Nhạc nền, Hiệu ứng và Lời thoại):
    /// - Nền Hiện tại (2020s): gió nhẹ miền Trung, tiếng chim hót thanh bình, côn trùng, sóng nước hào.
    /// - Nền 1972 (War1972): pháo vọng trầm từ xa, tiếng máy bay trinh sát, mưa mùa hè rả rích, lửa cháy âm ỉ.
    /// - Tiếng bước chân tự động đổi âm sắc theo bề mặt dưới chân Hải (Gạch/Đá, Cỏ, Bùn ướt 1972).
    /// - Âm thanh dội trầm khi chuyển thời kỳ, nhạc nền tưởng niệm nhẹ nhàng.
    /// Âm thật nằm ở Resources/RETURN72Audio (nguồn ghi trong FREESOUND_SOURCES.txt); âm tự tạo chỉ là dự phòng khi thiếu file.
    /// </summary>
    [DisallowMultipleComponent]
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        private AudioSource musicSource;        // nhạc Hiện tại (motif hiện tại)
        private AudioSource music1972Source;    // nhạc 1972 (motif riêng thời chiến), chuyển dần theo currentWarBlend
        private AudioSource ambientPresentSource;
        private AudioSource ambient1972Source;
        private AudioSource sfxSource;
        private AudioSource voiceSource;

        private AudioClip stepStoneClip;
        private AudioClip stepGrassClip;
        private AudioClip stepMudClip;
        private AudioClip eraEchoClip;
        private AudioClip distantArtilleryClip;
        private AudioClip relicPickupClip;
        private AudioClip voiceMurmurClip;

        // Âm thật trong Resources/RETURN72Audio (Freesound CC0). Mỗi loại có nhiều biến thể để không nghe lặp.
        private AudioClip[] stepStoneClips;
        private AudioClip[] stepGrassClips;
        private AudioClip[] stepMudClips;
        private AudioClip[] artilleryClips;
        private AudioClip lastStepClip;
        private const string AudioFolder = "RETURN72Audio/";

        private PlayerController trackedPlayer;
        private float stepDistanceAccum;
        private float distantShellTimer = 9f;
        private float targetWarBlend = 0f;
        private float currentWarBlend = 0f;

        // Checklist H1-08: ù tai sau tiếng nổ gần — mọi âm (trừ tiếng ù) nhỏ và đục đi rồi hồi dần.
        // AudioLowPassFilter không chạy trên WebGL, nên ở web chỉ còn phần nhỏ tiếng + tiếng ù.
        private AudioSource ringSource;
        private AudioClip earRingClip;
        private float earRingTime;
        private float earRingDuration = 1f;
        private float earRingStrength;
        private float duck = 1f;
        private AudioLowPassFilter[] lowPassFilters;

        // Checklist H1-13/H1-16: mức dồn dập của pháo kích 0..1 (do ArtilleryBarrageSystem đặt), nhạc 1972 dâng theo.
        private float warIntensityTarget;
        private float warIntensity;

        // Checklist H3-17: rời 1972 về hiện tại thì cắt phụt tiếng chiến tranh, im lặng một nhịp, rồi chim và gió mới lên dần.
        private float silenceCutTimer;      // còn bao lâu im lặng hoàn toàn
        private float presentReturnGain = 1f; // 0..1, tiếng hiện tại lên dần sau khoảng lặng
        // Checklist H4-10: trang kết Hồi 04 không nhạc, chỉ còn chim và gió.
        private bool endingSilence;
        private float musicEndingGain = 1f;

        // Checklist H1-16 / H2-17 / H3-18: mỗi Hồi 1972 một cue riêng (đều không khải hoàn).
        // Hồi 1: đàn dây hồi hộp dồn nhịp; Hồi 2: đàn dây đêm trầm buồn; Hồi 3 trở đi: đàn dây trầm, lặng dần.
        private AudioClip music1972Act1;
        private AudioClip music1972Act2;
        private AudioClip music1972Act3;
        private AudioClip pendingWarCue;
        private float warCueGain = 1f;

        // Checklist H1-14: về hiện tại sau Hồi 01 — một câu âm thanh (không lời) theo Lựa chọn 01, phát cuối khoảng lặng.
        private bool pendingReturnCue;
        private AudioClip radioStaticClip;
        private AudioClip breathClip;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureInstance()
        {
            if (Instance != null) return;
            var go = new GameObject("RETURN72_AudioManager");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<AudioManager>();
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

            // Tạo các GameObject con riêng cho từng AudioSource để KHÔNG BAO GIỜ trùng component trên cùng 1 GameObject (chuẩn Odin Validator!)
            musicSource = CreateChildSource("Channel_Music", loop: true);
            music1972Source = CreateChildSource("Channel_Music1972", loop: true);
            ambientPresentSource = CreateChildSource("Channel_AmbientPresent", loop: true);
            ambient1972Source = CreateChildSource("Channel_Ambient1972", loop: true);
            sfxSource = CreateChildSource("Channel_SFX", loop: false);
            voiceSource = CreateChildSource("Channel_Voice", loop: false);
            ringSource = CreateChildSource("Channel_EarRing", loop: false);
#if !UNITY_WEBGL || UNITY_EDITOR
            var muffled = new[] { musicSource, music1972Source, ambientPresentSource, ambient1972Source, sfxSource, voiceSource };
            lowPassFilters = new AudioLowPassFilter[muffled.Length];
            for (int i = 0; i < muffled.Length; i++)
            {
                lowPassFilters[i] = muffled[i].gameObject.AddComponent<AudioLowPassFilter>();
                lowPassFilters[i].cutoffFrequency = 22000f;
            }
#endif

            GenerateProceduralAudioClips();   // âm tự tạo, chỉ dùng khi thiếu file
            LoadRecordedClips();               // âm thật đè lên nếu có file
            ApplyVolumes();

            musicSource.Play();
            if (music1972Source.clip != null) music1972Source.Play();
            ambientPresentSource.Play();
            ambient1972Source.Play();
        }

        private AudioSource CreateChildSource(string childName, bool loop)
        {
            var child = new GameObject(childName);
            child.transform.SetParent(transform, false);
            var src = child.AddComponent<AudioSource>();
            src.loop = loop;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            return src;
        }

        private void OnEnable()
        {
            EventBus.Subscribe<TimelineChangedEvent>(OnTimelineChanged);
            EventBus.Subscribe<SettingsChangedEvent>(OnSettingsChanged);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<TimelineChangedEvent>(OnTimelineChanged);
            EventBus.Unsubscribe<SettingsChangedEvent>(OnSettingsChanged);
        }

        private void OnTimelineChanged(TimelineChangedEvent evt)
        {
            bool leavingWar = evt.Era != TimelineEra.War1972 && currentWarBlend > 0.5f;
            targetWarBlend = (evt.Era == TimelineEra.War1972) ? 1f : 0f;
            if (leavingWar)
            {
                int act = GameManager.Instance != null ? GameManager.Instance.CurrentAct : 1;
                silenceCutTimer = act >= 3 ? 3.0f : 1.4f;   // cuối cuộc chiến im lặng lâu hơn
                presentReturnGain = 0f;
                currentWarBlend = 0f;                        // cắt ngay, không chuyển chéo
                warIntensity = warIntensityTarget = 0f;
                if (sfxSource != null) sfxSource.Stop();     // dừng cả tiếng pháo đang vang
                if (SaveService.Instance.GetFlag("binary_choice_1_done") && !SaveService.Instance.GetFlag("act1_return_cue_played"))
                {
                    pendingReturnCue = true;
                }
                if (ringSource != null) ringSource.Stop();
                earRingStrength = 0f;
            }
        }

        /// <summary>Checklist H4-10: vào trang kết thì nhạc lặng dần, chỉ còn chim và gió hiện tại.</summary>
        public void EnterEndingSilence() { endingSilence = true; }

        /// <summary>Tiếng rè điện thoại dã chiến (dây đứt). Âm tự tạo.</summary>
        public void PlayRadioStatic(float seconds)
        {
            if (radioStaticClip == null) radioStaticClip = CreateRadioStaticClip(2.0f);
            if (sfxSource == null || radioStaticClip == null) return;
            sfxSource.pitch = 1f;
            sfxSource.PlayOneShot(radioStaticClip, 0.55f);
        }

        private void PlayAct1ReturnCue()
        {
            pendingReturnCue = false;
            SaveService.Instance.SetFlag("act1_return_cue_played", true);
            bool branchB = SaveService.Instance.GetFlag("binary_choice_1_branchB");
            AudioClip clip;
            if (branchB)
            {
                if (radioStaticClip == null) radioStaticClip = CreateRadioStaticClip(2.0f);
                clip = radioStaticClip;          // nhánh B (nối dây): tiếng rè, như vọng từ xa
            }
            else
            {
                if (breathClip == null) breathClip = CreateBreathClip();
                clip = breathClip;               // nhánh A (kéo người): tiếng thở dốc rất khẽ
            }
            // Câu thì thầm ("cảm ơn" / "…nghe rõ") cần thu giọng thật; khi chưa có, chỉ phát phần âm nền này.
            if (ringSource != null && clip != null)
            {
                ringSource.pitch = 1f;
                ringSource.PlayOneShot(clip, 0.32f);
            }
        }

        private static AudioClip CreateRadioStaticClip(float seconds)
        {
            const int sr = 22050;
            int n = Mathf.RoundToInt(sr * seconds);
            var d = new float[n];
            var rng = new System.Random(72);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (white - lp) * 0.35f;                       // bớt chói
                float crackle = rng.NextDouble() < 0.004 ? (float)(rng.NextDouble() * 2.0 - 1.0) * 0.9f : 0f;
                float flutter = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 7.3f * t);
                float env = Mathf.Min(1f, t * 20f) * Mathf.Clamp01((seconds - t) * 3f);
                d[i] = env * (lp * 0.5f * flutter + crackle);
            }
            var c = AudioClip.Create("R72_RadioStatic", n, 1, sr, false);
            c.SetData(d, 0);
            return c;
        }

        private static AudioClip CreateBreathClip()
        {
            // Hai hơi thở dốc: nhiễu lọc thấp, bao hình hít vào ngắn, thở ra dài.
            const int sr = 22050;
            float total = 3.2f;
            int n = Mathf.RoundToInt(sr * total);
            var d = new float[n];
            var rng = new System.Random(14);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (white - lp) * 0.12f;
                lp2 += (lp - lp2) * 0.3f;
                float env = 0f;
                for (int k = 0; k < 2; k++)
                {
                    float s0 = 0.2f + k * 1.5f;
                    float u = t - s0;
                    if (u > 0f && u < 0.45f) env += Mathf.Sin(Mathf.PI * u / 0.45f) * 0.6f;          // hít vào
                    float v = t - (s0 + 0.5f);
                    if (v > 0f && v < 0.8f) env += Mathf.Sin(Mathf.PI * v / 0.8f) * (1f - v / 1.6f);   // thở ra
                }
                d[i] = lp2 * env * 1.8f;
            }
            var c = AudioClip.Create("R72_Breath", n, 1, sr, false);
            c.SetData(d, 0);
            return c;
        }

        private AudioClip WarCueForAct(int act)
        {
            if (act <= 1) return music1972Act1;
            if (act == 2) return music1972Act2;
            return music1972Act3;
        }

        /// <summary>Đổi cue 1972 theo Hồi: đang nghe thì lặng dần ~2 giây rồi vào cue mới; chưa nghe thì đổi ngay.</summary>
        private void UpdateWarCue(float udt)
        {
            if (music1972Source == null) return;
            int act = GameManager.Instance != null ? GameManager.Instance.CurrentAct : 1;
            var want = WarCueForAct(act);
            if (want != null && want != music1972Source.clip && pendingWarCue != want)
            {
                pendingWarCue = want;
            }
            if (pendingWarCue != null)
            {
                if (currentWarBlend < 0.05f) warCueGain = 0f;   // không ai đang nghe: đổi ngay
                warCueGain = Mathf.MoveTowards(warCueGain, 0f, udt / 2f);
                if (warCueGain <= 0f)
                {
                    music1972Source.clip = pendingWarCue;
                    music1972Source.Play();
                    pendingWarCue = null;
                }
            }
            else
            {
                warCueGain = Mathf.MoveTowards(warCueGain, 1f, udt / 3f);
            }
        }

        /// <summary>Rời trang kết, tiếp tục tham quan: nhạc hiện tại trở lại dần.</summary>
        public void ExitEndingSilence() { endingSilence = false; }

        private void OnSettingsChanged(SettingsChangedEvent evt)
        {
            ApplyVolumes();
        }

        public void ApplyVolumes()
        {
            float mVol = GameManager.Instance != null ? GameManager.Instance.MusicVolume : 0.65f;
            float sVol = GameManager.Instance != null ? GameManager.Instance.SfxVolume : 0.85f;
            float vVol = GameManager.Instance != null ? GameManager.Instance.VoiceVolume : 0.95f;

            // Các file đã được cân mức to: nhạc -22 dB, nền -22/-24 dB, bước chân và pháo -26 dB (RMS).
            // Checklist H0-11/H1-16: mỗi thời một motif nhạc riêng, chuyển chéo cùng lúc với tiếng nền khi đổi thời.
            bool hasWarMusic = music1972Source != null && music1972Source.clip != null;
            float d = duck;
            float back = presentReturnGain;
            float mEnd = musicEndingGain;
            float warMusicGain = 1f + 0.45f * warIntensity;   // nhạc 1972 dâng dần theo pháo kích, không thành nhạc khải hoàn
            float bleedOut = 1f - 0.85f * memoryBleed;
            if (musicSource != null) musicSource.volume = d * back * mEnd * bleedOut * mVol * 0.45f * (hasWarMusic ? 1f - currentWarBlend : 1f);
            if (music1972Source != null) music1972Source.volume = hasWarMusic ? d * mEnd * warCueGain * mVol * 0.42f * warMusicGain * currentWarBlend : 0f;
            if (ambientPresentSource != null) ambientPresentSource.volume = d * back * sVol * 0.42f * (1f - currentWarBlend);
            if (ambient1972Source != null) ambient1972Source.volume = d * sVol * 0.50f * (1f + 0.25f * warIntensity) * Mathf.Max(currentWarBlend, 0.6f * memoryBleed);
            if (sfxSource != null) sfxSource.volume = d * sVol;
            if (voiceSource != null) voiceSource.volume = d * vVol * 0.85f;   // câu thoại (giọng tạm đã cân −20 dB RMS)
            if (ringSource != null) ringSource.volume = sVol;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (GameManager.Instance != null)
            {
                targetWarBlend = GameManager.Instance.CurrentEra == TimelineEra.War1972 ? 1f : 0f;
            }
            currentWarBlend = Mathf.MoveTowards(currentWarBlend, targetWarBlend, Time.unscaledDeltaTime * 0.8f);
            if (targetWarBlend < 0.5f) warIntensityTarget = 0f;
            warIntensity = Mathf.MoveTowards(warIntensity, warIntensityTarget, Time.unscaledDeltaTime * 0.08f);
            UpdateEarRinging(Time.unscaledDeltaTime);
            float udt = Time.unscaledDeltaTime;
            if (silenceCutTimer > 0f)
            {
                silenceCutTimer -= udt;
                if (silenceCutTimer <= 0f && pendingReturnCue) PlayAct1ReturnCue();
            }
            else presentReturnGain = Mathf.MoveTowards(presentReturnGain, 1f, udt / 3.5f);   // chim, gió lên trong ~3,5 giây
            musicEndingGain = Mathf.MoveTowards(musicEndingGain, endingSilence ? 0f : 1f, udt / (endingSilence ? 4f : 6f));
            UpdateWarCue(udt);
            UpdateVoiceQueue();
            ApplyVolumes();

            if (GameManager.Instance != null && GameManager.Instance.State == GameState.Paused) return;

            UpdatePlayerFootsteps(dt);
            Update1972DistantArtillery(dt);
        }

        private void UpdatePlayerFootsteps(float dt)
        {
            if (trackedPlayer == null)
            {
                trackedPlayer = FindAnyObjectByType<PlayerController>();
                if (trackedPlayer == null) return;
            }

            if (!trackedPlayer.enabled || !trackedPlayer.IsGrounded || trackedPlayer.CurrentSpeed < 0.35f)
            {
                return;
            }

            stepDistanceAccum += trackedPlayer.CurrentSpeed * dt;
            float strideLen = trackedPlayer.IsRunning ? 1.55f : (trackedPlayer.IsCrouching ? 0.95f : 1.18f);
            if (stepDistanceAccum >= strideLen)
            {
                stepDistanceAccum = 0f;
                PlaySurfaceFootstep(trackedPlayer.transform.position, trackedPlayer.IsCrouching);
            }
        }

        private void PlaySurfaceFootstep(Vector3 pos, bool isQuietCrouch)
        {
            if (sfxSource == null) return;

            bool is1972 = GameManager.Instance != null && GameManager.Instance.CurrentEra == TimelineEra.War1972;
            AudioClip clip = is1972 ? stepMudClip : stepGrassClip;
            AudioClip[] set = is1972 ? stepMudClips : stepGrassClips;

            if (Physics.Raycast(pos + Vector3.up * 0.4f, Vector3.down, out RaycastHit hit, 1.5f, ~0, QueryTriggerInteraction.Ignore))
            {
                string n = hit.collider.name.ToLowerInvariant();
                if (n.Contains("duongdi") || n.Contains("stone") || n.Contains("walkway") || n.Contains("loidi") || n.Contains("step") || n.Contains("plaza") || n.Contains("thanhco"))
                {
                    clip = stepStoneClip; set = stepStoneClips;
                }
                else if (is1972 || n.Contains("crater") || n.Contains("sand"))
                {
                    clip = stepMudClip; set = stepMudClips;
                }
                else
                {
                    clip = stepGrassClip; set = stepGrassClips;
                }
            }

            clip = PickVariant(set, clip, lastStepClip);
            lastStepClip = clip;
            float volScale = isQuietCrouch ? 0.3f : 0.6f;
            sfxSource.pitch = Random.Range(0.95f, 1.05f);
            sfxSource.PlayOneShot(clip, volScale);
        }

        private void Update1972DistantArtillery(float dt)
        {
            if (currentWarBlend < 0.6f) return;
            distantShellTimer -= dt;
            if (distantShellTimer <= 0f)
            {
                distantShellTimer = Random.Range(8.5f, 16.0f);
                var shell = PickVariant(artilleryClips, distantArtilleryClip, null);
                if (sfxSource != null && shell != null)
                {
                    sfxSource.pitch = Random.Range(0.9f, 1.04f);
                    sfxSource.PlayOneShot(shell, 0.6f);
                }
                // Chấn động nhẹ từ pháo xa (trầm mặc, không làm giật màn hình quá mức)
                EventBus.Publish(new PlayerShockFeedbackEvent { Intensity = 0.24f });
            }
        }

        /// <summary>Mức dồn dập của pháo kích 1972 (0 = mới vào, 1 = cao trào). Nhạc và nền chiến tranh dâng chậm theo.</summary>
        public void SetWarIntensity(float value)
        {
            warIntensityTarget = Mathf.Clamp01(value);
        }

        /// <summary>Tiếng nổ của một quả pháo trong đợt pháo kích; càng gần càng to và trầm.</summary>
        public void PlayShellImpact(float distance)
        {
            var shell = PickVariant(artilleryClips, distantArtilleryClip, null);
            if (sfxSource == null || shell == null) return;
            float near = Mathf.InverseLerp(40f, 4f, distance);
            sfxSource.pitch = Mathf.Lerp(1.0f, 0.82f, near) * Random.Range(0.96f, 1.03f);
            sfxSource.PlayOneShot(shell, Mathf.Lerp(0.55f, 1.0f, near));
        }

        /// <summary>Checklist H1-08: ù tai sau tiếng nổ gần. strength 0..1, kéo dài duration giây.</summary>
        public void TriggerEarRinging(float strength, float duration)
        {
            strength = Mathf.Clamp01(strength);
            if (strength < earRingStrength * Mathf.Clamp01(1f - earRingTime / earRingDuration)) return;
            earRingStrength = strength;
            earRingDuration = Mathf.Max(0.5f, duration);
            earRingTime = 0f;
            if (earRingClip == null) earRingClip = CreateEarRingClip();
            if (ringSource != null && earRingClip != null)
            {
                ringSource.Stop();
                ringSource.pitch = Random.Range(0.97f, 1.03f);
                ringSource.PlayOneShot(earRingClip, 0.16f + 0.22f * strength);
            }
        }

        private void UpdateEarRinging(float dt)
        {
            float k = 0f;
            if (earRingStrength > 0f)
            {
                earRingTime += dt;
                float t = Mathf.Clamp01(earRingTime / earRingDuration);
                k = earRingStrength * (1f - t * t);   // hồi chậm lúc đầu, nhanh dần về cuối
                if (t >= 1f) earRingStrength = 0f;
            }
            duck = 1f - 0.75f * k;
            if (lowPassFilters != null)
            {
                float cutoff = Mathf.Lerp(22000f, 650f, Mathf.Pow(k, 0.6f));
                for (int i = 0; i < lowPassFilters.Length; i++)
                {
                    if (lowPassFilters[i] != null) lowPassFilters[i].cutoffFrequency = cutoff;
                }
            }
        }

        private static AudioClip CreateEarRingClip()
        {
            // Tiếng ù cao ~3.9 kHz hơi rung, mờ dần trong 3 giây (âm tự tạo, không cần file).
            const int sr = 44100;
            int n = sr * 3;
            var data = new float[n];
            double phase = 0.0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Min(1f, t * 25f) * Mathf.Exp(-t * 1.1f);
                double f = 3900.0 + 18.0 * System.Math.Sin(2.0 * System.Math.PI * 5.5 * t);
                phase += 2.0 * System.Math.PI * f / sr;
                data[i] = env * (float)(0.8 * System.Math.Sin(phase) + 0.2 * System.Math.Sin(phase * 1.5));
            }
            var c = AudioClip.Create("R72_EarRing", n, 1, sr, false);
            c.SetData(data, 0);
            return c;
        }

        public void PlayEraTransitionEcho()
        {
            if (sfxSource != null && eraEchoClip != null)
            {
                sfxSource.pitch = 1.0f;
                sfxSource.PlayOneShot(eraEchoClip, 0.85f);
            }
        }

        public void PlayRelicPickupCue()
        {
            if (sfxSource != null && relicPickupClip != null)
            {
                sfxSource.pitch = 1.0f;
                sfxSource.PlayOneShot(relicPickupClip, 0.70f);
            }
        }

        // H3-07: khối 45–60 giây ở MP-04 — tiếng 1972 vọng dần vào hiện tại trước khi chuyển hồi (0..1).
        private float memoryBleed;
        public void SetMemoryBleed(float k) { memoryBleed = Mathf.Clamp01(k); }

        private bool voiceProtected;          // câu Hải vừa chọn: không bị câu kế tiếp cắt ngang
        private AudioClip pendingVoice;
        private float pendingVoicePitch = 1f;

        /// <summary>
        /// Đọc một câu thoại (dừng câu trước nếu còn đang đọc). holdUntilDone = true: câu này đọc trọn,
        /// câu gọi tới sau sẽ chờ nó xong mới phát (dùng cho câu Hải đọc lựa chọn của mình).
        /// </summary>
        public void PlayVoiceLine(AudioClip clip, float pitch = 1f, bool holdUntilDone = false)
        {
            if (voiceSource == null || clip == null) return;
            if (voiceProtected && voiceSource.isPlaying && !holdUntilDone)
            {
                pendingVoice = clip;
                pendingVoicePitch = pitch;
                return;
            }
            pendingVoice = null;
            voiceSource.Stop();
            voiceSource.clip = clip;
            voiceSource.pitch = pitch;
            voiceSource.Play();
            voiceProtected = holdUntilDone;
        }

        public void StopVoiceLine()
        {
            pendingVoice = null;
            if (voiceProtected) return;   // để Hải đọc nốt câu vừa chọn
            if (voiceSource != null && voiceSource.isPlaying && voiceSource.clip != null) voiceSource.Stop();
        }

        private void UpdateVoiceQueue()
        {
            if (voiceSource == null || voiceSource.isPlaying) return;
            voiceProtected = false;
            if (pendingVoice == null) return;
            var c = pendingVoice;
            pendingVoice = null;
            PlayVoiceLine(c, pendingVoicePitch);
        }

        public void PlayVoiceCue()
        {
            if (voiceSource != null && voiceMurmurClip != null)
            {
                voiceSource.pitch = Random.Range(0.95f, 1.04f);
                voiceSource.PlayOneShot(voiceMurmurClip, 0.65f);
            }
        }

        /// <summary>
        /// Nạp âm thật từ Resources/RETURN72Audio. Tên biến thể: step_stone, step_stone_2, step_stone_3...
        /// Thiếu file nào thì giữ âm tự tạo tương ứng.
        /// </summary>
        private void LoadRecordedClips()
        {
            var music = Resources.Load<AudioClip>(AudioFolder + "music_main");
            if (music != null) musicSource.clip = music;
            var music1972 = Resources.Load<AudioClip>(AudioFolder + "music_1972");
            music1972Act3 = music1972;
            music1972Act1 = Resources.Load<AudioClip>(AudioFolder + "music_1972_act1") ?? music1972;
            music1972Act2 = Resources.Load<AudioClip>(AudioFolder + "music_1972_act2") ?? music1972;
            var startCue = WarCueForAct(GameManager.Instance != null ? GameManager.Instance.CurrentAct : 1);
            if (startCue != null) music1972Source.clip = startCue;
            var present = Resources.Load<AudioClip>(AudioFolder + "amb_present");
            if (present != null) ambientPresentSource.clip = present;
            var war = Resources.Load<AudioClip>(AudioFolder + "amb_1972");
            if (war != null) ambient1972Source.clip = war;

            stepStoneClips = LoadVariants("step_stone");
            stepGrassClips = LoadVariants("step_grass");
            stepMudClips = LoadVariants("step_mud");
            artilleryClips = LoadVariants("artillery_distant");
            if (stepStoneClips.Length > 0) stepStoneClip = stepStoneClips[0];
            if (stepGrassClips.Length > 0) stepGrassClip = stepGrassClips[0];
            if (stepMudClips.Length > 0) stepMudClip = stepMudClips[0];
            if (artilleryClips.Length > 0) distantArtilleryClip = artilleryClips[0];

            var relic = Resources.Load<AudioClip>(AudioFolder + "relic_pickup");
            if (relic != null) relicPickupClip = relic;
            var echo = Resources.Load<AudioClip>(AudioFolder + "era_echo");
            if (echo != null) eraEchoClip = echo;

            Debug.Log($"[RETURN72 Audio] Nhạc {(music != null ? "file" : "tự tạo")} + nhạc 1972 {(music1972 != null ? "file" : "không có")}, nền {(present != null && war != null ? "file" : "tự tạo")}, " +
                      $"bước chân {stepStoneClips.Length}/{stepGrassClips.Length}/{stepMudClips.Length} biến thể, pháo {artilleryClips.Length} biến thể.");
        }

        private static AudioClip[] LoadVariants(string baseName)
        {
            var list = new System.Collections.Generic.List<AudioClip>();
            var first = Resources.Load<AudioClip>(AudioFolder + baseName);
            if (first != null) list.Add(first);
            for (int i = 2; i <= 16; i++)
            {
                var c = Resources.Load<AudioClip>($"{AudioFolder}{baseName}_{i}");
                if (c == null) break;
                list.Add(c);
            }
            return list.ToArray();
        }

        /// <summary>Chọn ngẫu nhiên một biến thể, tránh lặp lại đúng biến thể vừa phát.</summary>
        private static AudioClip PickVariant(AudioClip[] set, AudioClip fallback, AudioClip avoid)
        {
            if (set == null || set.Length == 0) return fallback;
            if (set.Length == 1) return set[0];
            AudioClip c;
            int guard = 0;
            do { c = set[Random.Range(0, set.Length)]; } while (c == avoid && ++guard < 8);
            return c;
        }

        private void GenerateProceduralAudioClips()
        {
            const int sr = 22050;

            // 1. Nhạc nền ngũ cung trầm mặc (8 giây loop liền mạch)
            int musicSamples = sr * 8;
            var musicData = new float[musicSamples];
            float[] notesHz = { 220.0f, 261.63f, 293.66f, 329.63f, 392.0f }; // A3 - C4 - D4 - E4 - G4
            for (int i = 0; i < musicSamples; i++)
            {
                float t = i / (float)sr;
                float env = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * t / 8f);
                int idx = Mathf.FloorToInt(t / 2f) % notesHz.Length;
                float f1 = notesHz[idx];
                float pad = Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.35f
                          + Mathf.Sin(2f * Mathf.PI * f1 * t) * 0.25f * Mathf.Sin(Mathf.PI * (t % 2f) / 2f);
                musicData[i] = pad * (0.4f + 0.6f * env) * 0.35f;
            }
            var mClip = AudioClip.Create("R72_MemorialMusic", musicSamples, 1, sr, false);
            mClip.SetData(musicData, 0);
            musicSource.clip = mClip;

            // 2. Nền Hiện tại: gió nhẹ + tiếng chim hót + sóng nước hào (6 giây loop)
            int ambLen = sr * 6;
            var presData = new float[ambLen];
            var rnd = new System.Random(1972);
            float lp = 0f;
            for (int i = 0; i < ambLen; i++)
            {
                float t = i / (float)sr;
                float white = (float)(rnd.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.96f + white * 0.04f; // Tiếng gió êm
                float bird = 0f;
                float bt = (t % 3.0f);
                if (bt > 0.8f && bt < 1.15f)
                {
                    float bf = 2100f + Mathf.Sin(bt * 45f) * 380f;
                    bird = Mathf.Sin(2f * Mathf.PI * bf * t) * 0.08f * Mathf.Sin((bt - 0.8f) / 0.35f * Mathf.PI);
                }
                presData[i] = lp * (0.35f + 0.15f * Mathf.Sin(t * 1.1f)) + bird;
            }
            var presClip = AudioClip.Create("R72_PresentAmbience", ambLen, 1, sr, false);
            presClip.SetData(presData, 0);
            ambientPresentSource.clip = presClip;

            // 3. Nền 1972: mưa mùa hè rả rích + tiếng động cơ máy bay trầm + lửa lách tách (6 giây loop)
            var warData = new float[ambLen];
            float rainLp = 0f;
            for (int i = 0; i < ambLen; i++)
            {
                float t = i / (float)sr;
                float w = (float)(rnd.NextDouble() * 2.0 - 1.0);
                rainLp = rainLp * 0.78f + w * 0.22f; // Mưa rơi đều
                float planeDrone = Mathf.Sin(2f * Mathf.PI * 68f * t + Mathf.Sin(t * 2f) * 0.5f) * 0.12f;
                float crackle = rnd.NextDouble() > 0.996 ? w * 0.28f : 0f;
                warData[i] = rainLp * 0.32f + planeDrone + crackle;
            }
            var warClip = AudioClip.Create("R72_War1972Ambience", ambLen, 1, sr, false);
            warClip.SetData(warData, 0);
            ambient1972Source.clip = warClip;

            // 4. Bước chân trên Đá/Gạch, Cỏ, và Bùn ướt
            stepStoneClip = MakeFootstepClip("Step_Stone", sr, 0.11f, 0.62f, 260f, rnd);
            stepGrassClip = MakeFootstepClip("Step_Grass", sr, 0.15f, 0.86f, 140f, rnd);
            stepMudClip   = MakeFootstepClip("Step_Mud",   sr, 0.19f, 0.80f, 95f,  rnd);

            // 5. Tiếng chuông & vang dội khi chuyển thời kỳ (2,4 giây)
            int echoLen = Mathf.RoundToInt(sr * 2.4f);
            var echoData = new float[echoLen];
            for (int i = 0; i < echoLen; i++)
            {
                float t = i / (float)sr;
                float decay = Mathf.Exp(-t * 1.45f);
                float bell = Mathf.Sin(2f * Mathf.PI * 196f * t) * 0.45f
                           + Mathf.Sin(2f * Mathf.PI * 392f * t) * 0.22f
                           + Mathf.Sin(2f * Mathf.PI * 587f * t) * 0.12f;
                echoData[i] = bell * decay;
            }
            eraEchoClip = AudioClip.Create("R72_EraEchoBell", echoLen, 1, sr, false);
            eraEchoClip.SetData(echoData, 0);

            // 6. Tiếng pháo vọng từ xa (1,8 giây)
            int shellLen = Mathf.RoundToInt(sr * 1.8f);
            var shellData = new float[shellLen];
            float slp = 0f;
            for (int i = 0; i < shellLen; i++)
            {
                float t = i / (float)sr;
                float w = (float)(rnd.NextDouble() * 2.0 - 1.0);
                slp = slp * 0.94f + w * 0.06f;
                float thump = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(72f, 32f, t) * t) * Mathf.Exp(-t * 3.8f);
                shellData[i] = (thump * 0.55f + slp * Mathf.Exp(-t * 1.8f) * 0.65f);
            }
            distantArtilleryClip = AudioClip.Create("R72_DistantArtillery", shellLen, 1, sr, false);
            distantArtilleryClip.SetData(shellData, 0);

            // 7. Âm nhặt kỷ vật & âm thoại nhẹ
            relicPickupClip = MakeToneClip("R72_RelicCue", sr, 0.55f, 440f, 659.25f);
            voiceMurmurClip = MakeToneClip("R72_VoiceCue", sr, 0.16f, 165f, 196f);
        }

        private static AudioClip MakeFootstepClip(string name, int sr, float dur, float lpFactor, float bodyHz, System.Random rnd)
        {
            int n = Mathf.RoundToInt(sr * dur);
            var d = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t / (dur * 0.35f));
                float w = (float)(rnd.NextDouble() * 2.0 - 1.0);
                lp = lp * lpFactor + w * (1f - lpFactor);
                float thud = Mathf.Sin(2f * Mathf.PI * bodyHz * t) * Mathf.Exp(-t * 28f);
                d[i] = (lp * 0.55f + thud * 0.45f) * env;
            }
            var c = AudioClip.Create(name, n, 1, sr, false);
            c.SetData(d, 0);
            return c;
        }

        private static AudioClip MakeToneClip(string name, int sr, float dur, float f1, float f2)
        {
            int n = Mathf.RoundToInt(sr * dur);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float f = t < dur * 0.5f ? f1 : f2;
                d[i] = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 4.5f) * 0.35f;
            }
            var c = AudioClip.Create(name, n, 1, sr, false);
            c.SetData(d, 0);
            return c;
        }
    }
}
