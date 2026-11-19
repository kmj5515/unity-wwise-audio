using System;
using System.Collections.Generic;
using AK.Wwise.Unity.WwiseAddressables;
using UnityEngine;

namespace Audio.Wwise
{
    /// <summary>
    /// ISoundBankBackend의 Wwise Addressables 구현. AkAddressableBankManager로 뱅크를 올리고 내린다.
    ///
    /// 참조 카운트는 SoundBankManager가 유일한 주인이다. 여기서는 뱅크마다 LoadBank 한 번, UnloadBank(ignoreRefCount: false) 한 번만 부른다.
    /// 패키지 특성에 맞춘 처리:
    ///  - 로드는 비동기(Addressables 에셋 로드 → LoadBankMemoryCopy). Load는 요청만 하고, Tick에서 상태를 보고
    ///    실패하면 LoadFailed를 발생시킨다. Wwise는 메모리에 없는 이벤트를 실패시키므로 재생 쪽은 IsReady를 보고 기다린다.
    ///  - 패키지의 UnloadBank는 언로드를 예약만 하고 DoUnloadBank()를 불러야 실제로 내린다(패키지는 언어 변경 때만 부름).
    ///  - 로드 중인 뱅크는 핸들이 없어 UnloadBank가 무시된다. 그래서 로드가 끝날 때까지 언로드를 미뤘다가 처리한다.
    ///  - 뱅크 데이터가 없으면 패키지가 Loading 상태로 멈추므로, 요청 전에 확인해 예외로 돌려준다.
    /// </summary>
    public sealed class WwiseSoundBankBackend : ISoundBankBackend
    {
        private readonly WwiseBankRegistry registry;
        private readonly Dictionary<string, Pending> pending = new(StringComparer.Ordinal);
        private readonly List<string> finished = new();
        private readonly List<string> failed = new();

        public WwiseSoundBankBackend(WwiseBankRegistry registry)
        {
            this.registry = registry != null ? registry : throw new ArgumentNullException(nameof(registry));
        }

        public event Action<string> LoadFailed;

        /// <summary>로드가 끝나지 않은 뱅크 수.</summary>
        public int PendingCount => pending.Count;

        public void Load(string bankName)
        {
            if (!registry.TryGet(bankName, out var bank))
                throw new KeyNotFoundException($"뱅크 '{bankName}'이(가) WwiseBankRegistry에 없습니다. 레지스트리에서 뱅크를 다시 수집하세요.");
            if (!HasPlatformData(bank))
                throw new InvalidOperationException($"뱅크 '{bankName}'에 현재 플랫폼 데이터가 없습니다. 사운드뱅크를 생성한 뒤 유니티로 다시 가져오세요.");

            if (pending.TryGetValue(bankName, out var existing))
            {
                // 아직 로드 중에 언로드→재요청: 미뤄 둔 언로드만 취소한다.
                existing.UnloadRequested = false;
                return;
            }

            _ = AkAddressableBankManager.Instance.LoadBank(bank);
            pending.Add(bankName, new Pending(bank));
        }

        public void Unload(string bankName)
        {
            if (pending.TryGetValue(bankName, out var loading))
            {
                loading.UnloadRequested = true;
                return;
            }

            if (registry.TryGet(bankName, out var bank)) UnloadNow(bank);
        }

        public bool IsReady(string bankName)
        {
            if (string.IsNullOrEmpty(bankName) || pending.ContainsKey(bankName)) return false;
            return registry.TryGet(bankName, out var bank) &&
                   bank.LoadState is BankLoadState.Loaded or BankLoadState.WaitingForPrepareEvent;
        }

        /// <summary>매 프레임 호출. 로드가 끝난 뱅크를 정리하고 실패를 알린다.</summary>
        public void Tick()
        {
            if (pending.Count == 0) return;

            foreach (var (bankName, p) in pending)
            {
                switch (p.Bank.LoadState)
                {
                    case BankLoadState.Loaded:
                    case BankLoadState.WaitingForPrepareEvent:
                        finished.Add(bankName);
                        if (p.UnloadRequested) UnloadNow(p.Bank);
                        break;

                    case BankLoadState.LoadFailed:
                    case BankLoadState.TimedOut:
                    case BankLoadState.Unloaded: // 언어별 데이터가 없을 때 패키지가 Unloaded로 되돌린다
                        finished.Add(bankName);
                        if (!p.UnloadRequested)
                        {
                            Debug.LogWarning($"[Audio.Wwise] 뱅크 '{bankName}' 로드 실패 ({p.Bank.LoadState})");
                            failed.Add(bankName);
                        }
                        break;

                    // Loading, WaitingForInitBankToLoad: 계속 기다린다
                }
            }

            foreach (var bankName in finished) pending.Remove(bankName);
            finished.Clear();

            // 구독자가 다시 Load를 불러도 되도록 순회가 끝난 뒤 알린다.
            foreach (var bankName in failed) LoadFailed?.Invoke(bankName);
            failed.Clear();
        }

        private static void UnloadNow(WwiseAddressableSoundBank bank)
        {
            if (!AkUnitySoundEngine.IsInitialized()) return; // 종료 중이면 엔진이 이미 모두 내렸다
            var manager = AkAddressableBankManager.Instance;
            manager.UnloadBank(bank, ignoreRefCount: false, removeFromBankDictionary: true);
            manager.DoUnloadBank();
        }

        private static bool HasPlatformData(WwiseAddressableSoundBank bank)
        {
            try
            {
                var data = bank.Data;
                return data != null && data.Count > 0;
            }
            catch (Exception) // 에디터에서 플랫폼 목록이 비어 있으면 Data 접근자가 던진다
            {
                return false;
            }
        }

        private sealed class Pending
        {
            public Pending(WwiseAddressableSoundBank bank) => Bank = bank;

            public WwiseAddressableSoundBank Bank { get; }
            public bool UnloadRequested;
        }
    }
}
