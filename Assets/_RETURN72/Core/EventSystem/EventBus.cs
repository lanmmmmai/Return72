using System;
using System.Collections.Generic;
using UnityEngine;

namespace RETURN72.Core
{
    public enum TimelineEra
    {
        Present2020s = 0,
        War1972 = 1
    }

    public enum GameState
    {
        Boot = 0,
        Menu = 1,
        Playing = 2,
        Cutscene = 3,
        Paused = 4
    }

    public struct GameStateChangedEvent
    {
        public GameState Previous;
        public GameState Current;
    }

    public struct TimelineChangedEvent
    {
        public TimelineEra Era;
        public bool IsInstant;
    }

    public struct ActChangedEvent
    {
        public int ActNumber; // 1..4 (Hồi 4 ẩn thanh trạng thái & icon nhiệm vụ)
    }

    public struct FlagChangedEvent
    {
        public string Key;
        public bool Value;
    }

    public struct ChoiceMadeEvent
    {
        public int ChoiceSlot; // 1, 2, hoặc 3 (3 lựa chọn nhị phân = 8 tổ hợp tâm lý, không điểm đạo đức)
        public string FlagKey;
        public bool ChosenBranchB;
        public string SummaryText;
    }

    public struct ItemCollectedEvent
    {
        public string ItemId;
        public string DisplayName;
        public string HistoricalNote;
        public string SourceReference;
    }

    public struct MissionStartedEvent
    {
        public string MissionId;
        public string MissionTitle;
        public string CurrentObjectiveText;
    }

    public struct ObjectiveUpdatedEvent
    {
        public string MissionId;
        public int ObjectiveIndex;
        public string ObjectiveText;
    }

    public struct MissionCompletedEvent
    {
        public string MissionId;
        public string MissionTitle;
        public string CompletionFlag;
    }

    public struct DialogueStartedEvent
    {
        public string DialogueId;
        public string NpcId;
    }

    public struct DialogueEndedEvent
    {
        public string DialogueId;
        public string NpcId;
    }

    public struct InteractionPromptEvent
    {
        public bool Visible;
        public string PromptLabel;
        public Vector3 WorldPosition;
    }

    public struct PlayerStaminaEvent
    {
        public float StaminaRatio;
        public bool IsExhausted;
        public bool IsCarryingComrade;
    }

    public struct PlayerShockFeedbackEvent
    {
        public float Intensity; // 0..1: rung camera nhẹ + chớp đỏ trầm mép màn hình (không máu me)
    }

    public struct SettingsChangedEvent
    {
        public int QualityLevel;
        public float CameraSensitivity;
        public float MusicVolume;
        public float SfxVolume;
        public float VoiceVolume;
        public bool SubtitlesEnabled;
    }

    /// <summary>
    /// Hệ thống sự kiện kiểu mạnh (Typed Generic EventBus) theo docs/GAME_ARCHITECTURE.md:
    /// Giúp Core, Player, Gameplay, Narrative, UI và Audio giao tiếp lỏng mà không phụ thuộc chéo.
    /// </summary>
    public static class EventBus
    {
        private static readonly Dictionary<Type, Delegate> Channels = new Dictionary<Type, Delegate>();

        public static void Subscribe<T>(Action<T> listener) where T : struct
        {
            if (listener == null) return;
            Type t = typeof(T);
            if (Channels.TryGetValue(t, out Delegate existing))
            {
                Channels[t] = Delegate.Combine(existing, listener);
            }
            else
            {
                Channels[t] = listener;
            }
        }

        public static void Unsubscribe<T>(Action<T> listener) where T : struct
        {
            if (listener == null) return;
            Type t = typeof(T);
            if (!Channels.TryGetValue(t, out Delegate existing)) return;
            Delegate updated = Delegate.Remove(existing, listener);
            if (updated == null) Channels.Remove(t);
            else Channels[t] = updated;
        }

        public static void Publish<T>(T evt) where T : struct
        {
            if (Channels.TryGetValue(typeof(T), out Delegate d) && d is Action<T> callback)
            {
                try
                {
                    callback.Invoke(evt);
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[RETURN72 EventBus] Lỗi khi xử lý sự kiện {typeof(T).Name}: {ex}");
                }
            }
        }

        public static void ClearAll()
        {
            Channels.Clear();
        }
    }
}
