using System;
using System.Collections.Generic;

namespace VervePlace.YandexGames
{
    public static class RemoteConfig
    {
        public static void GetFlags(Action<IReadOnlyDictionary<string, string>> onSuccessCallback,
            IReadOnlyDictionary<string, string> defaultFlags = null, IReadOnlyDictionary<string, string> clientFeatures = null,
            Action<string> onErrorCallback = null) =>
            SdkRequests.Query(SdkOperation.Flags, SdkMap<string>.Decode(onSuccessCallback, onErrorCallback), onErrorCallback,
                SdkMap<string>.Encode(defaultFlags), SdkMap<string>.Encode(clientFeatures));
    }
}
