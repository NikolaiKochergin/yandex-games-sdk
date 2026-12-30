using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.Scripting;

namespace VervePlace.YandexGames
{
    [Serializable]
    public class MultiplayerSessionsOpponent
    {
        [Preserve]
        public string id;

        [Preserve]
        public Meta meta;

        [Preserve]
        public Player player;

        [Preserve]
        public Transaction[] timeline;
        
        [Serializable]
        public class Meta
        {
            [Preserve]
            public int meta1;
            
            [Preserve]
            public int meta2;
            
            [Preserve]
            public int meta3;

            public bool hasMeta1, hasMeta2, hasMeta3;
        }
        
        [Serializable]
        public class Player
        {
            [Preserve]
            public string avatar;

            [Preserve]
            public string name;
        }
        
        [Serializable]
        public class Transaction
        {
            [Preserve]
            public string id;

            [Preserve, FormerlySerializedAs("payload")]
            public string payloadJson;

            [SerializeField] internal SdkMap<string> fields;
            [NonSerialized] private IReadOnlyDictionary<string, string> _payload;

            /// <summary>Scalar fields of the move. For nested game data use Read&lt;T&gt; or payloadJson.</summary>
            public IReadOnlyDictionary<string, string> payload => _payload ??=
                fields?.keys != null && fields.values != null && fields.keys.Length == fields.values.Length
                    ? fields.ToDictionary() : new Dictionary<string, string>();

            public bool hasPayload;

            public T Read<T>() where T : class =>
                hasPayload ? JsonUtility.FromJson<T>(payloadJson) : null;

            [Preserve]
            public int time;
        }
    }
}
