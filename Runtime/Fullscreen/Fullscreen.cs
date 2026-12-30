using System;
using System.Runtime.InteropServices;

namespace VervePlace.YandexGames
{
    public static class Fullscreen
    {
#if UNITY_EDITOR
        public static bool IsFullscreen => EditorSimulator.Instance.Fullscreen;
#else
        public static bool IsFullscreen => YandexGamesSDK.IsInitialized && ScreenIsFullScreen();
        [DllImport("__Internal")]
        private static extern bool ScreenIsFullScreen();
#endif
        public static void SetFullscreen(bool isFullscreen, Action<bool> successCallback = null, Action<string> errorCallback = null) =>
            SdkRequests.Call(SdkOperation.Fullscreen, result => successCallback?.Invoke(result == "true"),
                errorCallback, isFullscreen ? "on" : "off");
    }
}
