using System;

namespace VervePlace.YandexGames
{
    public static class Shortcut
    {
        public static void CanShowPrompt(Action<bool> resultCallback) => CanShowPrompt(resultCallback, null);
        public static void CanShowPrompt(Action<bool> resultCallback, Action<string> onErrorCallback) =>
            SdkRequests.Call(SdkOperation.CanShortcut, result => resultCallback?.Invoke(result == "true"), onErrorCallback);

        public static void ShowPrompt(Action<bool> resultCallback) => ShowPrompt(resultCallback, null);
        public static void ShowPrompt(Action<bool> resultCallback, Action<string> onErrorCallback) =>
            SdkRequests.Call(SdkOperation.Shortcut, result => resultCallback?.Invoke(result == "true"), onErrorCallback);
    }
}
