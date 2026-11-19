using UnityEngine;

namespace Audio
{
    /// <summary>
    /// 바닥 재질 표시. 콜라이더가 있는 오브젝트(또는 그 부모)에 붙이면 그 위를 걸을 때 발소리 스위치 값으로 쓰인다.
    /// 값은 Wwise 스위치 그룹(기본 Footstep_Surface)의 스위치 이름이다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FootstepSurface : MonoBehaviour
    {
        [SerializeField] private string surface = "Grass";

        public string Surface => surface ?? "";

        /// <summary>테스트·생성기용.</summary>
        public void SetSurface(string value) => surface = value;
    }
}
