using System;
using System.Collections.Generic;
using RETURN72.Audio;
using RETURN72.Characters;
using RETURN72.Core;
using RETURN72.Player;
using UnityEngine;

namespace RETURN72.World
{
    /// <summary>
    /// Hồi 04 · Cửa Tây hiện tại — ba đoạn ECHO theo docs/kich_ban/Hoi4_Thoai_NHAP.md (tác giả chọn Cách 2 cho câu kết).
    /// Không bắt buộc: ba vòng ký ức rất mờ, đứng yên 2 giây trong vòng thì phát. Mỗi đoạn đổi theo một lựa chọn:
    /// Đoạn 1 ← Lựa chọn 01 (Bộ đội 1), Đoạn 2 ← Lựa chọn 02 (Tín, hoặc im lặng), Đoạn 3 ← Lựa chọn 03 (Toàn).
    /// </summary>
    public static class Act4CuaTayEchoes
    {
        public const string Silent = "";   // nhánh im lặng (Đoạn 2, Lựa chọn 02 = đạn)

        public struct Echo
        {
            public string Speaker;
            public string Line;   // rỗng = im lặng
        }

        /// <summary>Ba đoạn ECHO cho tổ hợp cờ hiện tại; đoạn nào chưa có lựa chọn tương ứng thì Speaker rỗng (không phát).</summary>
        public static Echo[] Build(Func<string, bool> getFlag)
        {
            var e = new Echo[3];
            if (getFlag("binary_choice_1_done"))
            {
                e[0] = new Echo
                {
                    Speaker = "Bộ đội 1 (ký ức)",
                    Line = getFlag("binary_choice_1_branchB")
                        ? "Tôi không giận nữa. Sợi dây hôm ấy giữ cho cả tuyến còn nghe được nhau."
                        : "Sau này về quê, mỗi lần mưa to tôi lại nhớ đôi tay run run dỡ gạch."
                };
            }
            if (getFlag("binary_choice_2_done"))
            {
                e[1] = getFlag("binary_choice_2_branchB")
                    ? new Echo { Speaker = "(im lặng)", Line = Silent }
                    : new Echo { Speaker = "Tín (ký ức)", Line = "Tôi sống đến lúc tóc bạc. Cái bi đông móp, tôi vẫn còn giữ." };
            }
            if (getFlag("binary_choice_3_done"))
            {
                e[2] = new Echo
                {
                    Speaker = "Toàn (ký ức)",
                    Line = getFlag("binary_choice_3_branchB")
                        ? "Cuốn sổ ướt mất mấy trang. Những cái tên ấy, tôi học thuộc từ đêm đó."
                        : "Sang bờ, tôi đọc đủ tên. Có những tên tôi đọc hai lần, cho chắc."
                };
            }
            return e;
        }

        public static DialogueGraphSO ToGraph(Echo echo, int index)
        {
            var g = ScriptableObject.CreateInstance<DialogueGraphSO>();
            g.dialogueId = "Dialogue_Act4_Echo_" + (index + 1);
            g.entryNodeId = "e";
            g.nodes = new List<DialogueNodeData>
            {
                new DialogueNodeData { nodeId = "e", speakerName = echo.Speaker, subtitleText = echo.Line }
            };
            return g;
        }
    }

    /// <summary>Một vòng ký ức mờ ở Cửa Tây hiện tại (Hồi 04). Đứng yên trong vòng 2 giây thì phát đoạn ECHO tương ứng, một lần mỗi lượt vào.</summary>
    [DisallowMultipleComponent]
    public class Act4EchoSpot : MonoBehaviour
    {
        private const float Radius = 1.7f;
        private const float HoldSeconds = 2f;
        private int index;
        private float still;
        private bool played;
        private Vector3 lastPlayerPos;
        private Renderer ring;
        private AudioSource clinkSource;
        private static AudioClip clinkClip;

        public void Configure(int echoIndex, Renderer ringRenderer)
        {
            index = echoIndex;
            ring = ringRenderer;
        }

        private void Update()
        {
            var gm = GameManager.Instance;
            bool active = gm != null && gm.CurrentAct >= 4 && gm.CurrentEra == TimelineEra.Present2020s;
            var echo = Act4CuaTayEchoes.Build(SaveService.Instance.GetFlag)[index];
            bool has = !string.IsNullOrEmpty(echo.Speaker);
            if (ring != null) ring.enabled = active && has && !played;
            if (!active) { played = false; still = 0f; return; }   // rời Hồi 04 / hiện tại: lần sau nghe lại được
            if (!has || played || gm.State != GameState.Playing) return;
            if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueOpen) return;

            var pc = FindAnyObjectByType<PlayerController>();
            if (pc == null) return;
            var p = pc.transform.position;
            bool inside = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(transform.position.x, transform.position.z)) <= Radius;
            bool moving = (p - lastPlayerPos).sqrMagnitude > 0.0004f;
            lastPlayerPos = p;
            still = inside && !moving ? still + Time.deltaTime : 0f;
            if (still < HoldSeconds) return;

            played = true;
            if (string.IsNullOrEmpty(echo.Line))
            {
                PlayClink();   // nhánh im lặng: chỉ một tiếng nắp bi đông chạm gạch, giữa tiếng gió và chim sẵn có
            }
            else
            {
                DialogueManager.Instance?.StartDialogue(Act4CuaTayEchoes.ToGraph(echo, index), "Act4_Echo_" + (index + 1));
            }
        }

        private void PlayClink()
        {
            if (clinkSource == null)
            {
                clinkSource = gameObject.AddComponent<AudioSource>();
                clinkSource.playOnAwake = false;
                clinkSource.spatialBlend = 0f;
            }
            if (clinkClip == null) clinkClip = CreateClinkClip();
            float sVol = GameManager.Instance != null ? GameManager.Instance.SfxVolume : 0.85f;
            clinkSource.PlayOneShot(clinkClip, 0.35f * sVol);
        }

        private static AudioClip CreateClinkClip()
        {
            // Tiếng kim loại nhôm mỏng chạm gạch: vài họa âm không điều hòa, tắt nhanh.
            const int sr = 22050;
            int n = sr;
            var d = new float[n];
            float[] f = { 1870f, 2960f, 4410f, 5230f };
            float[] a = { 0.55f, 0.3f, 0.18f, 0.1f };
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float s = 0f;
                for (int k = 0; k < f.Length; k++) s += a[k] * Mathf.Sin(2f * Mathf.PI * f[k] * t) * Mathf.Exp(-t * (9f + k * 5f));
                d[i] = s * Mathf.Min(1f, t * 800f);
            }
            var c = AudioClip.Create("R72_CanteenClink", n, 1, sr, false);
            c.SetData(d, 0);
            return c;
        }
    }
}
