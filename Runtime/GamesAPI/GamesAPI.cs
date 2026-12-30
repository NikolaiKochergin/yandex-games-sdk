using System;
using System.Runtime.InteropServices;

namespace VervePlace.YandexGames
{
    public static class GamesAPI
    {
        public static void GetAllGames(Action<AllGameInfosResponse> onSuccessCallback, Action<string> onErrorCallback = null) =>
            SdkRequests.Query(SdkOperation.Games, onSuccessCallback, onErrorCallback);

        public static void GetGameByID(int id, Action<GameInfoResponse> onSuccessCallback, Action<string> onErrorCallback = null) =>
            GetGameByID(id.ToString(System.Globalization.CultureInfo.InvariantCulture), onSuccessCallback, onErrorCallback);

        public static void GetGameByID(string id, Action<GameInfoResponse> onSuccessCallback, Action<string> onErrorCallback = null)
        {
            if (!long.TryParse(id, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture,
                    out long number) || number <= 0 || number > 9007199254740991L)
            {
                SdkRequests.Fail(onErrorCallback, "Expected a positive numeric game ID.");
                return;
            }
            SdkRequests.Query<GameInfoResponse>(SdkOperation.Game, response =>
            {
                if (response == null || !response.isAvailable || response.game == null)
                    response = new GameInfoResponse { isAvailable = false, game = null };
                onSuccessCallback?.Invoke(response);
            }, onErrorCallback, id);
        }

        public static void OpenLink(string url)
        {
#if UNITY_EDITOR
            EditorSimulator.Instance.Log("Open link (simulated) " + url);
#else
            GamesAPIOpenLink(url);
#endif
        }

        [DllImport("__Internal")]
        private static extern void GamesAPIOpenLink(string url);
    }
}
