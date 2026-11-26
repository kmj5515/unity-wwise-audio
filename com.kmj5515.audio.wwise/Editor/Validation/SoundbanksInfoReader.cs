using System;
using System.Collections.Generic;
using System.IO;
using Audio.Validation;
using UnityEditor;
using UnityEngine;

namespace Audio.Wwise.Editor
{
    /// <summary>
    /// Wwise가 사운드뱅크를 만들 때 함께 쓰는 SoundbanksInfo.json에서 이름 목록을 만든다.
    /// 이 파일은 "실제로 뱅크에 들어간" 오브젝트만 담는다. 그래서 Wwise 프로젝트에는 있지만 어느 뱅크에도
    /// 안 들어간 이벤트도 없다고 나온다. 런타임에 못 쓰는 것은 같으므로 의도한 동작이다.
    /// </summary>
    public static class SoundbanksInfoReader
    {
        public const string FileName = "SoundbanksInfo.json";

        public static AudioNameCatalog Parse(string json, AudioNameCatalog into = null)
        {
            var catalog = into ?? new AudioNameCatalog();
            if (string.IsNullOrWhiteSpace(json)) return catalog;

            var root = JsonUtility.FromJson<Root>(json);
            var banks = root?.SoundBanksInfo?.SoundBanks;
            if (banks == null) return catalog;

            foreach (var bank in banks)
            {
                if (bank == null) continue;
                catalog.Add(AudioNameKind.Bank, bank.ShortName);
                AddAll(catalog, AudioNameKind.Event, bank.Events);
                AddAll(catalog, AudioNameKind.AuxBus, bank.AuxBusses);
                AddAll(catalog, AudioNameKind.Rtpc, bank.GameParameters);
                if (bank.SwitchGroups == null) continue;
                foreach (var group in bank.SwitchGroups)
                {
                    if (group == null) continue;
                    catalog.AddSwitch(group.Name, null);
                    if (group.Switches == null) continue;
                    foreach (var value in group.Switches)
                        if (value != null) catalog.AddSwitch(group.Name, value.Name);
                }
            }
            return catalog;
        }

        /// <summary>프로젝트 안의 모든 SoundbanksInfo.json(플랫폼별)을 합친다. 하나도 없으면 null.</summary>
        public static AudioNameCatalog LoadFromProject(out List<string> sourcePaths)
        {
            sourcePaths = new List<string>();
            AudioNameCatalog catalog = null;
            foreach (var guid in AssetDatabase.FindAssets("SoundbanksInfo t:TextAsset"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!string.Equals(Path.GetFileName(path), FileName, StringComparison.OrdinalIgnoreCase)) continue;
                catalog = Parse(File.ReadAllText(path), catalog);
                sourcePaths.Add(path);
            }
            return catalog;
        }

        private static void AddAll(AudioNameCatalog catalog, AudioNameKind kind, Named[] items)
        {
            if (items == null) return;
            foreach (var item in items)
                if (item != null) catalog.Add(kind, item.Name);
        }

        // JsonUtility는 필드 이름이 JSON 키와 같아야 한다.
#pragma warning disable 0649
        [Serializable] private sealed class Root { public Info SoundBanksInfo; }
        [Serializable] private sealed class Info { public Bank[] SoundBanks; }

        [Serializable]
        private sealed class Bank
        {
            public string ShortName;
            public Named[] Events;
            public Named[] AuxBusses;
            public Named[] GameParameters;
            public SwitchGroup[] SwitchGroups;
        }

        [Serializable] private sealed class Named { public string Name; }

        [Serializable]
        private sealed class SwitchGroup
        {
            public string Name;
            public Named[] Switches;
        }
#pragma warning restore 0649
    }
}
