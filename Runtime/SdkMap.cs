using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace VervePlace.YandexGames
{
    [Serializable]
    internal sealed class SdkMap<T>
    {
        public string[] keys;
        public T[] values;

        internal static string Encode(IReadOnlyDictionary<string, T> data)
        {
            var entries = data?.ToArray() ?? Array.Empty<KeyValuePair<string, T>>();
            return JsonUtility.ToJson(new SdkMap<T>
            {
                keys = entries.Select(pair => pair.Key).ToArray(),
                values = entries.Select(pair => pair.Value).ToArray()
            });
        }

        internal static string Selection(IReadOnlyList<string> keys) =>
            JsonUtility.ToJson(new SdkMap<T> { keys = keys?.Distinct().ToArray() ?? Array.Empty<string>() });

        internal static Action<SdkMap<T>> Decode(Action<IReadOnlyDictionary<string,T>> success, Action<string> error) =>
            map =>
            {
                if (map?.keys == null || map.values == null || map.keys.Length != map.values.Length)
                {
                    SdkRequests.Fail(error, "Invalid SDK dictionary.");
                    return;
                }
                success?.Invoke(map.ToDictionary());
            };

        internal Dictionary<string, T> ToDictionary()
        {
            var data = new Dictionary<string, T>(keys.Length);
            for (int i = 0; i < keys.Length; ++i) data[keys[i]] = values[i];
            return data;
        }
    }
}
