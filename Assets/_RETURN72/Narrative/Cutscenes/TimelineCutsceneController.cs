using System;
using RETURN72.Core;
using UnityEngine;
using UnityEngine.Playables;

namespace RETURN72.Narrative
{
    /// <summary>
    /// Bộ điều khiển Cutscene sử dụng trực tiếp Unity PlayableDirector để chuyển mượt giữa Hiện tại (2020s) ↔ Năm 1972
    /// và dàn dựng các mốc Hồi 1–4 (Hồi 4 tại MP-05 Cửa Tây khép lại tôn nghiêm ngoài màn hình).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayableDirector))]
    public class TimelineCutsceneController : MonoBehaviour
    {
        public static TimelineCutsceneController Instance { get; private set; }

        private PlayableDirector director;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureInstance()
        {
            if (Instance != null) return;
            var go = new GameObject("RETURN72_TimelineCutsceneDirector");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<TimelineCutsceneController>();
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
            director = GetComponent<PlayableDirector>();
            director.playOnAwake = false;
            director.timeUpdateMode = DirectorUpdateMode.UnscaledGameTime;
        }

        public void TransitionToEra(TimelineEra era, int actNumber, string title, string subtitle, Action onMidpoint = null, Action onComplete = null, bool warmFlash = true)
        {
            var asset = ScriptableObject.CreateInstance<EraTransitionPlayableAsset>();
            asset.targetEra = era;
            asset.targetAct = actNumber;
            asset.durationSeconds = 2.6;
            asset.bannerTitle = title;
            asset.bannerSubtitle = subtitle;

            director.playableAsset = asset;
            director.Play();

            SceneLoader.Instance?.PlayEraTransitionBanner(title, subtitle, () =>
            {
                GameManager.Instance?.SetAct(actNumber);
                GameManager.Instance?.SetTimelineEra(era, instant: false);
                onMidpoint?.Invoke();
            }, holdSeconds: 1.5f, warmFlash: warmFlash, onCompleted: onComplete);
        }

        public void PlayNamedCutscene(string cutsceneId)
        {
            if (string.IsNullOrEmpty(cutsceneId)) return;
            SaveService.Instance.SetFlag("cutscene_" + cutsceneId, true);

            if (cutsceneId == "Act1_CuaDong")
            {
                TransitionToEra(
                    TimelineEra.War1972, 1,
                    "HỒI I — CỬA ĐÔNG THÀNH CỔ (THÁNG 7/1972)",
                    "Đêm vượt sông đầu tiên. Tiểu đội trinh sát nhận lệnh bám trụ tuyến tường phía Đông.",
                    warmFlash: true);
            }
            else if (cutsceneId == "Act2_HamDinhTinhTruong")
            {
                TransitionToEra(
                    TimelineEra.War1972, 2,
                    "HỒI II — HẦM DINH TỈNH TRƯỞNG (TÁI DỰNG)",
                    "Phía ngoài Cổng Tây sát bờ sông Thạch Hãn — Sở chỉ huy và trạm phẫu thuật tiền phương trong mưa bom.",
                    warmFlash: true);
            }
            else if (cutsceneId == "Echo_ReturnPresent")
            {
                TransitionToEra(
                    TimelineEra.Present2020s, 2,
                    "TIẾNG VỌNG BẾN VƯỢT — TRỞ VỀ HIỆN TẠI",
                    RETURN72.Auth.Return72PlayerName.Apply("Sóng nước Thạch Hãn lặng dần. Trước mắt Hải lại là bến thả hoa thanh bình hôm nay..."),
                    warmFlash: false);
            }
            else if (cutsceneId == "Act3_GocDongBac")
            {
                TransitionToEra(
                    TimelineEra.Present2020s, 3,
                    "HỒI III — DẤU TÍCH GÓC ĐÔNG BẮC",
                    "Những bức tường gạch rêu phong chi chít vết đạn kể tiếp câu chuyện của tháng Chín năm 1972.",
                    warmFlash: false);
            }
            else if (cutsceneId == "Act4_CuaTay_Closure")
            {
                // Hồi 4: Hải hy sinh NGOÀI MÀN HÌNH (off-screen) tại Cửa Tây một cách tôn nghiêm, trở về dòng sông ánh sáng
                TransitionToEra(
                    TimelineEra.Present2020s, 4,
                    "HỒI IV — CỬA TÂY (16/9/1972)",
                    "\"Đò xuôi Thạch Hãn xin chèo nhẹ / Đáy sông còn đó bạn tôi nằm...\"\nKý ức khép lại trong tiếng chuông Thành cổ ngân dài bên bờ sông.",
                    onMidpoint: () =>
                    {
                        SaveService.Instance.SetFlag("completed_story_closure_mp05", true);
                        SaveService.Instance.SaveToDisk();
                    },
                    onComplete: () =>
                    {
                        RETURN72.UI.Act4MemorialEpilogue.ShowEpilogue();
                    },
                    warmFlash: false);
            }
        }
    }
}
