using System;
using UnityEngine.Scripting;

namespace VervePlace.YandexGames
{
    [Serializable]
    public class GameInfo
    {
        [field: Preserve] 
        public int appID;

        // Exact ID from the SDK, including leading zeroes. appID remains for existing callers.
        [Preserve] public string appIDString;

        [field: Preserve] 
        public string title;
        
        [field: Preserve] 
        public string url;
        
        [field: Preserve] 
        public string coverURL;
        
        [field: Preserve] 
        public string iconURL;
    }
}
