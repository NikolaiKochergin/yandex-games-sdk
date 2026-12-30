using System;

namespace VervePlace.YandexGames
{
    public static class Clipboard
    {
        public static void Write(string text) => Write(text, null);
        public static void Write(string text, Action<string> onErrorCallback) =>
            SdkRequests.Call(SdkOperation.Clipboard, null, onErrorCallback, text);
    }
}
