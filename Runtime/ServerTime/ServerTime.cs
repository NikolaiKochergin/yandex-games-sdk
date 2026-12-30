using System;
using System.Runtime.InteropServices;

namespace VervePlace.YandexGames
{
    public static class ServerTime
    {
        public static long Milliseconds => YandexGamesSDK.IsInitialized ? ReadTime()
            : throw new InvalidOperationException("Initialize the SDK before reading server time.");

        public static DateTime Date => DateTimeOffset.FromUnixTimeMilliseconds(Milliseconds).UtcDateTime;
#if UNITY_EDITOR
        private static long ReadTime() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + EditorSimulator.Instance.Settings.timeOffsetMs;
#else
        private static long ReadTime() => long.Parse(ServerTimeGetTime(), System.Globalization.CultureInfo.InvariantCulture);
#endif

        [DllImport("__Internal")]
        private static extern string ServerTimeGetTime();
    }
}
