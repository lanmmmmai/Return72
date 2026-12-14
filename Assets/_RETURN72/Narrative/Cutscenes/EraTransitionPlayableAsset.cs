using RETURN72.Core;
using UnityEngine;
using UnityEngine.Playables;

namespace RETURN72.Narrative
{
    /// <summary>
    /// PlayableAsset chuẩn của hệ thống Director/Timeline trong Unity 6, đứng đầu file trùng tên class để lưu .asset hợp lệ.
    /// </summary>
    [CreateAssetMenu(menuName = "RETURN72/Narrative/Era Transition Playable", fileName = "TL_EraTransition")]
    public class EraTransitionPlayableAsset : PlayableAsset
    {
        public TimelineEra targetEra = TimelineEra.War1972;
        public int targetAct = 1;
        public double durationSeconds = 2.8;
        public string bannerTitle = "RETURN 72 — 1972";
        [TextArea(2, 4)]
        public string bannerSubtitle = "81 ngày đêm bảo vệ Thành cổ Quảng Trị (28/6 – 16/9/1972)";
        public bool isClosureAct4 = false;

        public override double duration => durationSeconds;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            var playable = ScriptPlayable<EraTransitionPlayableBehaviour>.Create(graph);
            var b = playable.GetBehaviour();
            b.TargetEra = targetEra;
            b.TargetAct = targetAct;
            b.BannerTitle = bannerTitle;
            b.BannerSubtitle = bannerSubtitle;
            b.IsClosureAct4 = isClosureAct4;
            return playable;
        }
    }

    /// <summary>
    /// PlayableBehaviour thực thi kịch bản chuyển thời kỳ & mốc Hồi 1–4 trên Unity PlayableDirector.
    /// </summary>
    public class EraTransitionPlayableBehaviour : PlayableBehaviour
    {
        public TimelineEra TargetEra;
        public int TargetAct;
        public string BannerTitle;
        public string BannerSubtitle;
        public bool IsClosureAct4;

        private bool midpointTriggered;

        public override void OnBehaviourPlay(Playable playable, FrameData info)
        {
            midpointTriggered = false;
            GameManager.Instance?.SetState(GameState.Cutscene);
            RETURN72.Audio.AudioManager.Instance?.PlayEraTransitionEcho();
            EventBus.Publish(new PlayerShockFeedbackEvent { Intensity = 0.55f });
        }

        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            double dur = playable.GetDuration();
            double time = playable.GetTime();
            if (!midpointTriggered && dur > 0.1 && time >= dur * 0.42)
            {
                midpointTriggered = true;
                if (TargetAct >= 1 && TargetAct <= 4)
                {
                    GameManager.Instance?.SetAct(TargetAct);
                }
                GameManager.Instance?.SetTimelineEra(TargetEra, instant: false);
            }
        }

        public override void OnBehaviourPause(Playable playable, FrameData info)
        {
            if (playable.GetTime() >= playable.GetDuration() - 0.05)
            {
                if (GameManager.Instance != null && GameManager.Instance.State == GameState.Cutscene)
                {
                    GameManager.Instance.SetState(GameState.Playing);
                }
            }
        }
    }
}
