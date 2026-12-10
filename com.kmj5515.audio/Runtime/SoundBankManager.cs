using System;
using System.Collections.Generic;
using UnityEngine;

namespace Audio
{
    /// <summary>사운드 엔진에 뱅크를 실제로 올리고 내리는 부분. Wwise 구현체가 담당한다.</summary>
    public interface ISoundBankBackend
    {
        /// <summary>
        /// 뱅크 로드를 요청한다. 바로 알 수 있는 실패(등록되지 않은 뱅크 등)는 예외를 던진다.
        /// 로드가 비동기로 끝나는 백엔드는 나중에 실패하면 LoadFailed를 발생시킨다. Load 안에서는 발생시키지 않는다.
        /// </summary>
        void Load(string bankName);

        void Unload(string bankName);

        /// <summary>
        /// 로드가 끝나 이벤트를 바로 재생할 수 있으면 true. 동기 백엔드는 Load가 성공하면 곧바로 true.
        /// 사운드 엔진은 메모리에 없는 이벤트를 큐에 넣지 않고 실패시키므로, 재생 쪽은 이 값을 보고 기다린다.
        /// </summary>
        bool IsReady(string bankName);

        /// <summary>요청이 받아들여진 뒤 비동기 로드가 실패했을 때 발생한다. 인자는 뱅크 이름.</summary>
        event Action<string> LoadFailed;
    }

    /// <summary>뱅크 하나에 대한 소유권 1개. Dispose하면 참조 카운트가 줄어든다. 여러 번 호출해도 안전하다.</summary>
    public interface ISoundBankHandle : IDisposable
    {
        string BankName { get; }
        bool IsDisposed { get; }

        /// <summary>뱅크가 올라와 이벤트를 재생할 수 있으면 true. 로드에 실패했거나 이미 내려갔으면 false.</summary>
        bool IsReady { get; }
    }

    [Serializable]
    public sealed class SoundBankOptions
    {
        /// <summary>
        /// 참조 카운트가 0이 된 뒤 실제 언로드까지 기다리는 시간(초).
        /// 앰비언스 페이드 아웃·짧은 소리 꼬리보다 길어야 한다. 재생 중인 소리의 뱅크를 내리면 사운드 엔진이 오류를 낸다.
        /// </summary>
        public float UnloadDelaySeconds = 10f;
    }

    /// <summary>디버그 표시용 뱅크 하나의 스냅샷.</summary>
    public readonly struct BankEntryInfo
    {
        public BankEntryInfo(string bankName, int refCount, bool isReady, float unloadIn)
        {
            BankName = bankName;
            RefCount = refCount;
            IsReady = isReady;
            UnloadIn = unloadIn;
        }

        public string BankName { get; }
        public int RefCount { get; }

        /// <summary>로드가 끝나 이벤트를 재생할 수 있으면 true. false면 아직 올라오는 중이다.</summary>
        public bool IsReady { get; }

        /// <summary>참조 0으로 언로드를 기다리는 중이면 남은 초, 아니면 -1.</summary>
        public float UnloadIn { get; }
    }

    /// <summary>
    /// 사운드뱅크 참조 카운트 관리.
    ///  1) 같은 뱅크를 여러 곳(존, 이미터)에서 요청해도 한 번만 올린다.
    ///  2) 마지막 핸들이 해제되면 UnloadDelaySeconds 뒤에 내린다. 그 사이 다시 요청되면 그대로 재사용한다.
    ///     존 경계를 오가며 들어갔다 나왔다 할 때 뱅크를 반복해서 올리고 내리는 것을 막는다.
    ///  3) 로드에 실패하면 등록하지 않으므로 다음 요청에서 다시 시도한다.
    ///     비동기 실패(backend.LoadFailed)는 항목을 지운다. 기존 핸들의 Dispose는 아무 일도 하지 않고, 다음 Acquire가 다시 로드한다.
    /// 지연 언로드는 Tick()에서 처리한다. 시간은 생성자에서 주입할 수 있고 기본은 Time.realtimeSinceStartup이다.
    /// </summary>
    public sealed class SoundBankManager : IDisposable
    {
        private readonly ISoundBankBackend backend;
        private readonly SoundBankOptions options;
        private readonly Func<float> clock;
        private readonly Dictionary<string, Entry> entries = new(StringComparer.Ordinal);
        private readonly List<Entry> unloadBuffer = new();
        private bool disposed;

        public SoundBankManager(ISoundBankBackend backend, SoundBankOptions options = null, Func<float> clock = null)
        {
            this.backend = backend ?? throw new ArgumentNullException(nameof(backend));
            this.options = options ?? new SoundBankOptions();
            this.clock = clock ?? (() => Time.realtimeSinceStartup);
            backend.LoadFailed += OnLoadFailed;
        }

        /// <summary>현재 올라가 있는 뱅크 수. 지연 언로드를 기다리는 뱅크도 포함한다.</summary>
        public int LoadedCount => entries.Count;

        public bool IsLoaded(string bankName) => bankName != null && entries.ContainsKey(bankName);

        /// <summary>요청된 뱅크가 실제로 올라와 이벤트를 재생할 수 있으면 true.</summary>
        public bool IsReady(string bankName) => IsLoaded(bankName) && backend.IsReady(bankName);

        public int GetRefCount(string bankName) =>
            bankName != null && entries.TryGetValue(bankName, out var entry) ? entry.RefCount : 0;

        /// <summary>지금까지 backend에 요청한 실제 로드 수. 같은 뱅크 공유·지연 언로드 중 재사용은 세지 않는다.</summary>
        public int TotalLoadCount { get; private set; }

        /// <summary>지금까지 실제로 내린 수(지연 언로드 + Dispose). 비동기 로드 실패는 세지 않는다.</summary>
        public int TotalUnloadCount { get; private set; }

        public float UnloadDelaySeconds => options.UnloadDelaySeconds;

        /// <summary>디버그 표시용: 지금 가진 뱅크를 results에 채운다(먼저 비움).</summary>
        public void GetEntries(List<BankEntryInfo> results)
        {
            if (results == null) throw new ArgumentNullException(nameof(results));
            results.Clear();
            float now = clock();
            foreach (var entry in entries.Values)
            {
                float unloadIn = entry.RefCount == 0
                    ? Math.Max(0f, options.UnloadDelaySeconds - (now - entry.ReleasedAt))
                    : -1f;
                results.Add(new BankEntryInfo(entry.BankName, entry.RefCount, backend.IsReady(entry.BankName), unloadIn));
            }
        }

        public ISoundBankHandle Acquire(string bankName)
        {
            if (disposed) throw new ObjectDisposedException(nameof(SoundBankManager));
            if (string.IsNullOrEmpty(bankName)) throw new ArgumentException("뱅크 이름이 비어 있습니다.", nameof(bankName));

            if (!entries.TryGetValue(bankName, out var entry))
            {
                backend.Load(bankName); // 실패하면 예외가 그대로 나가고 등록하지 않는다
                TotalLoadCount++;
                entry = new Entry(bankName);
                entries.Add(bankName, entry);
            }

            entry.RefCount++;
            return new Handle(this, entry);
        }

        /// <summary>지연 언로드 처리. 런타임에선 매 프레임(또는 주기적으로) 호출한다.</summary>
        public void Tick()
        {
            if (disposed) return;

            float now = clock();
            foreach (var entry in entries.Values)
            {
                if (entry.RefCount == 0 && now - entry.ReleasedAt >= options.UnloadDelaySeconds)
                    unloadBuffer.Add(entry);
            }

            foreach (var entry in unloadBuffer) UnloadNow(entry);
            unloadBuffer.Clear();
        }

        /// <summary>참조 여부와 관계없이 모든 뱅크를 내린다. 남아 있는 핸들의 Dispose는 아무 일도 하지 않는다.</summary>
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            backend.LoadFailed -= OnLoadFailed;

            foreach (var entry in entries.Values)
            {
                entry.Unloaded = true;
                backend.Unload(entry.BankName);
                TotalUnloadCount++;
            }
            entries.Clear();
        }

        private void UnloadNow(Entry entry)
        {
            entries.Remove(entry.BankName);
            entry.Unloaded = true;
            backend.Unload(entry.BankName);
            TotalUnloadCount++;
        }

        /// <summary>로드되지 않았으니 backend.Unload는 부르지 않는다.</summary>
        private void OnLoadFailed(string bankName)
        {
            if (bankName == null || !entries.TryGetValue(bankName, out var entry)) return;
            entries.Remove(bankName);
            entry.Unloaded = true;
        }

        private void Release(Entry entry)
        {
            if (entry.Unloaded || entry.RefCount <= 0) return;
            if (--entry.RefCount == 0) entry.ReleasedAt = clock();
        }

        private sealed class Entry
        {
            public Entry(string bankName) => BankName = bankName;

            public string BankName { get; }
            public int RefCount;
            public float ReleasedAt;
            public bool Unloaded;
        }

        private sealed class Handle : ISoundBankHandle
        {
            private readonly SoundBankManager owner;
            private readonly Entry entry;

            public Handle(SoundBankManager owner, Entry entry)
            {
                this.owner = owner;
                this.entry = entry;
            }

            public string BankName => entry.BankName;
            public bool IsDisposed { get; private set; }
            public bool IsReady => !entry.Unloaded && owner.backend.IsReady(entry.BankName);

            public void Dispose()
            {
                if (IsDisposed) return;
                IsDisposed = true;
                owner.Release(entry);
            }
        }
    }
}
