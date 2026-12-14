using UnityEngine;

namespace RETURN72.Narrative
{
    [CreateAssetMenu(menuName = "RETURN72/Narrative/Memory Point", fileName = "MP_New")]
    public class MemoryPointSO : ScriptableObject
    {
        public string pointCode = "MP-01";
        public string title = "Cửa Đông Thành cổ";
        public MemoryPointKind kind = MemoryPointKind.Gateway;
        public int targetAct = 1;
        public string cutsceneId = "Act1_CuaDong";
        public bool isReconstruction = false;
        [Range(60f, 90f)]
        public float echoReturnDelaySeconds = 65f;
        [TextArea(2, 4)]
        public string inscription = "";
    }

    public enum MemoryPointKind
    {
        Gateway = 0,
        Echo = 1,
        Closure = 2
    }
}
