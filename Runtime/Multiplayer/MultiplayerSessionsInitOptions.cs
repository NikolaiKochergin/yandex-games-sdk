using System;
using UnityEngine.Scripting;

namespace VervePlace.YandexGames
{
    [Serializable]
    public class MultiplayerSessionsInitOptions
    {
        [Preserve]
        public int count;

        [Preserve] 
        public bool isEventBased;

        [Preserve] 
        public int maxOpponentTurnTime;

        [Preserve] 
        public MultiplayerSessionsMetaRanges meta;
        
        [Serializable]
        public class MultiplayerSessionsMetaRanges
        {
            [Preserve] 
            public Meta meta1;
            
            [Preserve] 
            public Meta meta2;
            
            [Preserve] 
            public Meta meta3;
            
            [Serializable]
            public class Meta
            {
                [Preserve]
                public int max;
                
                [Preserve]
                public int min;
            }
        }
    }
}