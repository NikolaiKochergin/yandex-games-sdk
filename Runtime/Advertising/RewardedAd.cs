using System;

namespace VervePlace.YandexGames
{
    public static class RewardedAd
    {
        public static void Show(Action onOpenCallback = null, Action onRewardedCallback = null,
            Action onCloseCallback = null, Action<string> onErrorCallback = null) =>
            AdSession.Show(true, onOpenCallback, onRewardedCallback, _ => onCloseCallback?.Invoke(), onErrorCallback, null);
    }
}
