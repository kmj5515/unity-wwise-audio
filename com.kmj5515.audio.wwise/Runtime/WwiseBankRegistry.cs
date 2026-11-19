using System.Collections.Generic;
using AK.Wwise.Unity.WwiseAddressables;
using UnityEngine;

namespace Audio.Wwise
{
    /// <summary>
    /// 뱅크 이름 → WwiseAddressableSoundBank 에셋. 존 프로필은 뱅크를 이름(문자열)으로만 알고, 여기서 에셋을 찾는다.
    /// 목록은 인스펙터의 수집 버튼이 프로젝트의 뱅크 에셋으로 채운다. Init 뱅크는 통합이 직접 올리므로 넣지 않는다.
    /// </summary>
    [CreateAssetMenu(menuName = "Audio/Wwise Bank Registry", fileName = "WwiseBankRegistry")]
    public sealed class WwiseBankRegistry : ScriptableObject
    {
        public const string InitBankName = "Init";

        [SerializeField] private List<WwiseAddressableSoundBank> banks = new();

        private Dictionary<string, WwiseAddressableSoundBank> byName;

        public IReadOnlyList<WwiseAddressableSoundBank> Banks => banks;

        public bool TryGet(string bankName, out WwiseAddressableSoundBank bank)
        {
            bank = null;
            if (string.IsNullOrEmpty(bankName)) return false;
            if (byName == null) Rebuild();
            return byName.TryGetValue(bankName, out bank) && bank != null;
        }

        internal void SetBanks(IEnumerable<WwiseAddressableSoundBank> newBanks)
        {
            banks.Clear();
            banks.AddRange(newBanks);
            byName = null;
        }

        private void OnValidate() => byName = null;

        private void Rebuild()
        {
            byName = new Dictionary<string, WwiseAddressableSoundBank>(System.StringComparer.Ordinal);
            foreach (var bank in banks)
            {
                if (bank == null) continue;
                if (!byName.TryAdd(bank.name, bank))
                    Debug.LogWarning($"[Audio.Wwise] 뱅크 이름 '{bank.name}'이 레지스트리에 중복됨. 첫 번째만 사용", this);
            }
        }
    }
}
