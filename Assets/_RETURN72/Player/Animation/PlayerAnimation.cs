using System.Collections.Generic;
using System.Threading.Tasks;
using GLTFast;
using RETURN72.Core;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace RETURN72.Player
{
    /// <summary>
    /// Quản lý mô hình 3D có khung xương 35 xương + Animator cho nhân vật chính Hải ở cả 2 thời kỳ:
    /// - Hiện tại (2020s): hai_2020.glb (sinh viên Lịch sử 20 tuổi).
    /// - Năm 1972: hai_1972.glb (chiến sĩ trinh sát đội mũ cối, mang ba lô balo.glb và bi đông binhnuoc.glb).
    /// Đồng bộ đầy đủ 7 trạng thái chuyển động: Idle, Walk, Run, Jump, Crouch, Carry, Interact
    /// qua Animator + RuntimeAnimatorController (hoặc PlayableGraph / Legacy Animation từ glTFast).
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerAnimation : MonoBehaviour
    {
        [SerializeField] private RuntimeAnimatorController animatorController;

        private GameObject currentVisualRoot;
        private TimelineEra loadedEra = (TimelineEra)(-1);
        private bool isLoadingModel;
        private Task activeLoadTask;

        private Animator rigAnimator;
        private Animation legacyAnim;
        private string activeClipName = "";
        private float oneShotTimer = 0f;

        private static readonly int HashSpeed = Animator.StringToHash("Speed");
        private static readonly int HashGrounded = Animator.StringToHash("IsGrounded");
        private static readonly int HashCrouch = Animator.StringToHash("IsCrouching");
        private static readonly int HashCarry = Animator.StringToHash("IsCarrying");
        private static readonly int HashJump = Animator.StringToHash("TriggerJump");
        private static readonly int HashInteract = Animator.StringToHash("TriggerInteract");

        private void OnEnable()
        {
            EventBus.Subscribe<TimelineChangedEvent>(OnTimelineChanged);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<TimelineChangedEvent>(OnTimelineChanged);
        }

        private void Start()
        {
            var pc = GetComponent<PlayerController>();
            if (pc != null && !pc.enabled)
            {
                // Đang chạy Intro điện ảnh (đoàn sinh viên bước qua cầu): ẩn bản sao PlayerController để không bị trùng người
                var capsuleVis = transform.Find("Visual");
                if (capsuleVis != null) capsuleVis.gameObject.SetActive(false);
                return;
            }
            TimelineEra initialEra = GameManager.Instance != null ? GameManager.Instance.CurrentEra : TimelineEra.Present2020s;
            _ = LoadEraCharacterModelAsync(initialEra);
        }

        public void SetVisualVisible(bool visible)
        {
            if (currentVisualRoot != null)
            {
                currentVisualRoot.SetActive(visible);
            }
            else if (visible)
            {
                TimelineEra era = GameManager.Instance != null ? GameManager.Instance.CurrentEra : TimelineEra.Present2020s;
                _ = LoadEraCharacterModelAsync(era);
            }
        }

        private void OnTimelineChanged(TimelineChangedEvent evt)
        {
            _ = LoadEraCharacterModelAsync(evt.Era);
        }

        public async Task LoadEraCharacterModelAsync(TimelineEra era)
        {
            if (isLoadingModel && activeLoadTask != null)
            {
                if (loadedEra == era)
                {
                    await activeLoadTask;
                    return;
                }
                await activeLoadTask;
            }
            if (currentVisualRoot != null && loadedEra == era)
            {
                currentVisualRoot.SetActive(true);
                return;
            }

            activeLoadTask = LoadEraCharacterModelInternalAsync(era);
            await activeLoadTask;
        }

        private async Task LoadEraCharacterModelInternalAsync(TimelineEra era)
        {
            isLoadingModel = true;
            loadedEra = era;

            // Ẩn khối capsule tạm thời ("Visual") trên Player prefab
            var capsuleVis = transform.Find("Visual");
            if (capsuleVis != null)
            {
                capsuleVis.gameObject.SetActive(false);
            }

            // Nếu MemorialChamberSequence từng gắn Hai_1972_Soldier cũ thì dọn sạch để tránh trùng 2 mô hình
            var oldSoldier = transform.Find("Hai_1972_Soldier");
            if (oldSoldier != null)
            {
                Destroy(oldSoldier.gameObject);
            }

            string primaryGlb = (era == TimelineEra.War1972) ? "hai_1972.glb" : "hai_2020.glb";
            string fallbackGlb = (era == TimelineEra.War1972) ? "bodoi1.glb" : "nam1.glb";

            string path = Return72ModelPaths.Resolve(primaryGlb);
            if (!Return72ModelPaths.Exists(path))
            {
                path = Return72ModelPaths.Resolve(fallbackGlb);
            }
            if (!Return72ModelPaths.Exists(path))
            {
                isLoadingModel = false;
                return;
            }

            if (currentVisualRoot != null)
            {
                Destroy(currentVisualRoot);
            }

            currentVisualRoot = new GameObject(era == TimelineEra.War1972 ? "Hai_Model_1972" : "Hai_Model_2020");
            currentVisualRoot.transform.SetParent(transform, false);
            currentVisualRoot.transform.localPosition = Vector3.zero;
            currentVisualRoot.transform.localRotation = Quaternion.identity;

            bool loaded = await Return72RuntimeGltfCache.InstantiateIntoAsync(path, currentVisualRoot.transform, keepCpuMeshReadable: true);
            if (!loaded || this == null || currentVisualRoot == null)
            {
                if (currentVisualRoot != null) Destroy(currentVisualRoot);
                isLoadingModel = false;
                return;
            }

            NormalizeHeightAndGroundShoes(currentVisualRoot.transform, targetHeightMeters: 1.76f);
            SetupAnimatorAndClips(currentVisualRoot);

            var weaponPose = GetComponent<PlayerWeaponPose>();
            if (era == TimelineEra.War1972 && GetComponent<PlayerController>() != null)
            {
                if (weaponPose == null) weaponPose = gameObject.AddComponent<PlayerWeaponPose>();
                weaponPose.Bind(currentVisualRoot);
            }
            else if (weaponPose != null)
            {
                weaponPose.Unbind();
            }

            if (era == TimelineEra.War1972)
            {
                // hai_1972.glb đã tích hợp sẵn mũ cối, ba lô, bao xe đạn và súng AK-47 trên cùng mesh khung xương chuẩn,
                // không gắn chồng thêm balo.glb / sungchinh.glb rời để tránh trùng 2 khẩu súng / 2 ba lô!
                currentVisualRoot.SetActive(true);
            }
            else
            {
                var pc = GetComponent<PlayerController>();
                if (pc != null && !pc.enabled && GameManager.Instance != null && GameManager.Instance.State != GameState.Playing)
                {
                    currentVisualRoot.SetActive(false);
                }
            }

            activeClipName = "";
            isLoadingModel = false;
        }

        private async Task Attach1972ScoutGearAsync(Transform modelRoot)
        {
            Transform spineUpper = null;
            Transform spineHip = null;
            Transform handRight = null;
            foreach (var t in modelRoot.GetComponentsInChildren<Transform>(true))
            {
                if (t == null) continue;
                if (t.name == "spine.002") spineUpper = t;
                else if (t.name == "spine") spineHip = t;
                else if (t.name == "hand.R" || (handRight == null && t.name == "forearm.R")) handRight = t;
            }

            if (spineUpper != null)
            {
                await AttachBoneAccessoryAsync(spineUpper, "balo.glb", "Hai_1972_Backpack", 0.42f,
                    new Vector3(0f, 0.04f, -0.16f), new Vector3(0f, 180f, 0f));
            }
            if (spineHip != null)
            {
                await AttachBoneAccessoryAsync(spineHip, "binhnuoc.glb", "Hai_1972_Canteen", 0.20f,
                    new Vector3(0.16f, -0.02f, -0.05f), new Vector3(0f, 90f, 12f));
            }
            if (handRight != null)
            {
                await AttachBoneAccessoryAsync(handRight, "sungchinh.glb", "Hai_1972_RifleAK", 0.78f,
                    new Vector3(0.02f, 0.06f, 0.14f), new Vector3(-75f, 0f, 90f));
            }
        }

        private static async Task AttachBoneAccessoryAsync(Transform bone, string fileName, string goName, float targetWorldMeters, Vector3 worldOffsetLocalDir, Vector3 localEuler)
        {
            string fullPath = Return72ModelPaths.Resolve(fileName);
            if (!Return72ModelPaths.Exists(fullPath) || bone == null) return;

            var holder = new GameObject(goName);
            bool ok = await Return72RuntimeGltfCache.InstantiateIntoAsync(fullPath, holder.transform);
            if (!ok || bone == null)
            {
                Destroy(holder);
                return;
            }

            var renderers = holder.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                float maxDim = Mathf.Max(b.size.x, b.size.y, b.size.z);
                if (maxDim > 0.005f)
                {
                    holder.transform.localScale = Vector3.one * (targetWorldMeters / maxDim);
                }
            }

            holder.transform.position = bone.position + bone.TransformDirection(worldOffsetLocalDir);
            holder.transform.rotation = bone.rotation * Quaternion.Euler(localEuler);
            holder.transform.SetParent(bone, true);
        }

        private void NormalizeHeightAndGroundShoes(Transform modelRoot, float targetHeightMeters)
        {
            var renderers = modelRoot.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);

            float maxDim = Mathf.Max(b.size.x, b.size.y, b.size.z);
            if (maxDim > 0.01f)
            {
                float sc = targetHeightMeters / maxDim;
                modelRoot.localScale = Vector3.one * sc;
            }

            // Đặt đế giày chạm đúng đáy CharacterController
            float lowestWorldY = float.MaxValue;
            foreach (var smr in modelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || smr.sharedMesh == null) continue;
                smr.updateWhenOffscreen = true;
                var baked = new Mesh();
                smr.BakeMesh(baked);
                var verts = baked.vertices;
                for (int i = 0; i < verts.Length; i++)
                {
                    float wy = smr.transform.TransformPoint(verts[i]).y;
                    if (wy < lowestWorldY) lowestWorldY = wy;
                }
                Destroy(baked);
            }

            float ccBottomWorldY = transform.position.y;
            var cc = GetComponent<CharacterController>();
            if (cc != null)
            {
                ccBottomWorldY = transform.position.y + cc.center.y - cc.height * 0.5f;
            }

            if (lowestWorldY < float.MaxValue)
            {
                modelRoot.position += new Vector3(0f, ccBottomWorldY - lowestWorldY, 0f);
            }
        }

        private void SetupAnimatorAndClips(GameObject modelRoot)
        {
            legacyAnim = modelRoot.GetComponentInChildren<Animation>(true);
            if (legacyAnim != null)
            {
                legacyAnim.playAutomatically = false;
                legacyAnim.cullingType = AnimationCullingType.AlwaysAnimate;
                foreach (AnimationState st in legacyAnim)
                {
                    if (st == null) continue;
                    bool isOneShot = st.name.Contains("Jump") || st.name.Contains("Interact");
                    st.wrapMode = isOneShot ? WrapMode.Once : WrapMode.Loop;
                }

                // QUAN TRỌNG: Khi glTFast đã gắn Legacy Animation 35 xương (Idle, Walk, Run, Crouch, Carry, Jump, Interact),
                // TUYỆT ĐỐI KHÔNG gắn thêm Mecanim Animator có state rỗng (Write Defaults) đè lên cùng cây xương vì sẽ khóa cứng khớp chân!
                var strayAnimator = modelRoot.GetComponent<Animator>();
                if (strayAnimator != null)
                {
                    strayAnimator.enabled = false;
                }
                rigAnimator = null;
                activeClipName = "";
                PlayClipCrossFade("Idle", 0.05f, lockDuration: 0f, playbackSpeed: 1f);
                return;
            }

            // Dự phòng Mecanim Animator chỉ khi model không dùng Legacy Animation
            rigAnimator = modelRoot.GetComponent<Animator>();
            if (rigAnimator == null)
            {
                rigAnimator = modelRoot.AddComponent<Animator>();
            }
            if (animatorController == null)
            {
                animatorController = Resources.Load<RuntimeAnimatorController>("RETURN72Animations/AC_Player_Hai");
            }
            if (animatorController != null)
            {
                rigAnimator.runtimeAnimatorController = animatorController;
            }
            rigAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        public void TriggerJumpAnimation()
        {
            if (rigAnimator != null && rigAnimator.runtimeAnimatorController != null)
            {
                rigAnimator.SetTrigger(HashJump);
            }
            PlayClipCrossFade("Jump", 0.08f, lockDuration: 0.55f, playbackSpeed: 1.05f);
        }

        public void TriggerInteractAnimation()
        {
            if (rigAnimator != null && rigAnimator.runtimeAnimatorController != null)
            {
                rigAnimator.SetTrigger(HashInteract);
            }
            PlayClipCrossFade("Interact", 0.12f, lockDuration: 0.72f, playbackSpeed: 1.0f);
        }

        public void SyncLocomotion(float normalizedSpeed, bool isRunning, bool isGrounded, bool isCrouching, bool isCarrying, float dt)
        {
            if (rigAnimator != null && rigAnimator.runtimeAnimatorController != null)
            {
                rigAnimator.SetFloat(HashSpeed, normalizedSpeed);
                rigAnimator.SetBool(HashGrounded, isGrounded);
                rigAnimator.SetBool(HashCrouch, isCrouching);
                rigAnimator.SetBool(HashCarry, isCarrying);
            }

            if (oneShotTimer > 0f)
            {
                oneShotTimer -= dt;
                return;
            }

            string targetState;
            float animSpeed = 1.0f;
            if (!isGrounded)
            {
                targetState = "Jump";
                animSpeed = 1.0f;
            }
            else if (isCarrying)
            {
                targetState = "Carry";
                animSpeed = normalizedSpeed > 0.05f ? 1.05f : 0.0f;
            }
            else if (isCrouching)
            {
                targetState = "Crouch";
                animSpeed = normalizedSpeed > 0.05f ? 1.10f : 0.0f;
            }
            else if (normalizedSpeed > 0.04f)
            {
                if (isRunning)
                {
                    targetState = "Run";
                    animSpeed = Mathf.Lerp(0.95f, 1.22f, Mathf.Clamp01(normalizedSpeed));
                }
                else
                {
                    targetState = "Walk";
                    animSpeed = Mathf.Lerp(0.82f, 1.25f, Mathf.Clamp01(normalizedSpeed / 0.42f));
                }
            }
            else
            {
                targetState = "Idle";
                animSpeed = 1.0f;
            }

            PlayClipCrossFade(targetState, 0.14f, lockDuration: 0f, playbackSpeed: animSpeed);
        }

        private void PlayClipCrossFade(string desiredName, float fadeSeconds, float lockDuration, float playbackSpeed = 1f)
        {
            if (legacyAnim == null) return;

            string resolved = ResolveClipName(desiredName);
            if (string.IsNullOrEmpty(resolved)) return;

            var state = legacyAnim[resolved];
            if (state != null)
            {
                state.wrapMode = (lockDuration > 0f) ? WrapMode.ClampForever : WrapMode.Loop;
                state.speed = playbackSpeed;
            }

            if (resolved == activeClipName && lockDuration <= 0f && legacyAnim.isPlaying) return;

            legacyAnim.CrossFade(resolved, fadeSeconds);
            activeClipName = resolved;
            if (lockDuration > 0f)
            {
                oneShotTimer = lockDuration;
            }
        }

        private string ResolveClipName(string desired)
        {
            if (legacyAnim == null) return null;
            if (legacyAnim.GetClip(desired) != null) return desired;

            string lower = desired.ToLowerInvariant();
            foreach (AnimationState st in legacyAnim)
            {
                if (st != null && st.name.ToLowerInvariant().Contains(lower))
                {
                    return st.name;
                }
            }
            if (desired == "Crouch" || desired == "Carry")
            {
                return ResolveClipName("Walk");
            }
            if (desired == "Jump" || desired == "Interact")
            {
                return ResolveClipName("Idle");
            }
            return null;
        }
    }
}
