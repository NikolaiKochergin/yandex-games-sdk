using System;

namespace VervePlace.YandexGames
{
    public static class InterstitialAd
    {
        public static void Show(Action onOpenCallback = null, Action<bool> wasShownOnCloseCallback = null,
            Action<string> onErrorCallback = null, Action onOfflineCallback = null) =>
            AdSession.Show(false, onOpenCallback, null, wasShownOnCloseCallback, onErrorCallback, onOfflineCallback);
    }
}
