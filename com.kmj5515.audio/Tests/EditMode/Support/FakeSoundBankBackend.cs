using System;
using System.Collections.Generic;

namespace Audio.Tests
{
    /// <summary>
    /// Load/Unload 호출을 기록하는 가짜 백엔드. FailingBanks에 넣은 뱅크는 로드에 실패한다.
    /// 기본은 동기(Load 즉시 준비). Async를 켜면 FinishLoading/FailAsync 전까지 준비되지 않는다.
    /// </summary>
    public sealed class FakeSoundBankBackend : ISoundBankBackend
    {
        public readonly List<string> Loads = new();
        public readonly List<string> Unloads = new();
        public readonly HashSet<string> FailingBanks = new();
        private readonly HashSet<string> loading = new();
        private readonly HashSet<string> ready = new();

        /// <summary>true면 Load 뒤 FinishLoading을 불러야 준비된다.</summary>
        public bool Async;

        public event Action<string> LoadFailed;

        public void Load(string bankName)
        {
            if (FailingBanks.Contains(bankName))
                throw new InvalidOperationException($"Failed to load bank '{bankName}'.");
            Loads.Add(bankName);
            if (Async) loading.Add(bankName);
            else ready.Add(bankName);
        }

        public void Unload(string bankName)
        {
            Unloads.Add(bankName);
            loading.Remove(bankName);
            ready.Remove(bankName);
        }

        public bool IsReady(string bankName) => ready.Contains(bankName);

        public void FinishLoading(string bankName)
        {
            if (loading.Remove(bankName)) ready.Add(bankName);
        }

        public void FailAsync(string bankName)
        {
            loading.Remove(bankName);
            LoadFailed?.Invoke(bankName);
        }
    }
}
