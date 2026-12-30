using System;

namespace VervePlace.YandexGames
{
    public static class Leaderboard
    {
        public static void GetDescription(string leaderboardName, Action<LeaderboardDescriptionResponse> onSuccessCallback, Action<string> onErrorCallback = null)
        {
            if (leaderboardName == null) throw new ArgumentNullException(nameof(leaderboardName));
            if (string.IsNullOrWhiteSpace(leaderboardName)) { SdkRequests.Fail(onErrorCallback, "Missing leaderboard name."); return; }
            SdkRequests.Read((transport, id) =>
                transport.Description(id, leaderboardName),
                onSuccessCallback, onErrorCallback);
        }

        public static void SetScore(string leaderboardName, int score, Action onSuccessCallback = null, Action<string> onErrorCallback = null, string extraData = "")
        {
            if (leaderboardName == null) throw new ArgumentNullException(nameof(leaderboardName));
            if (string.IsNullOrWhiteSpace(leaderboardName)) { SdkRequests.Fail(onErrorCallback, "Missing leaderboard name."); return; }
            if (score < 0) { SdkRequests.Fail(onErrorCallback, "Score must be non-negative."); return; }
            SdkRequests.Send((transport, id) =>
                transport.SetScore(id, leaderboardName, score, extraData ?? string.Empty),
                _ => onSuccessCallback?.Invoke(), onErrorCallback);
        }

        public static void GetPlayerEntry(string leaderboardName, Action<LeaderboardEntryResponse> onSuccessCallback, Action<string> onErrorCallback = null, ProfilePictureSize pictureSize = ProfilePictureSize.medium)
        {
            if (leaderboardName == null) throw new ArgumentNullException(nameof(leaderboardName));
            if (string.IsNullOrWhiteSpace(leaderboardName)) { SdkRequests.Fail(onErrorCallback, "Missing leaderboard name."); return; }
            SdkRequests.Read((transport, id) =>
                transport.PlayerEntry(id, leaderboardName, pictureSize.ToString()),
                onSuccessCallback, onErrorCallback);
        }

        public static void GetEntries(string leaderboardName, Action<LeaderboardGetEntriesResponse> onSuccessCallback, Action<string> onErrorCallback = null, int topPlayersCount = 5, int competingPlayersCount = 5, bool includeSelf = true, ProfilePictureSize pictureSize = ProfilePictureSize.medium)
        {
            if (leaderboardName == null) throw new ArgumentNullException(nameof(leaderboardName));
            if (string.IsNullOrWhiteSpace(leaderboardName)) { SdkRequests.Fail(onErrorCallback, "Missing leaderboard name."); return; }
            if (topPlayersCount < 1 || topPlayersCount > 20 || competingPlayersCount < 1 || competingPlayersCount > 10)
            {
                SdkRequests.Fail(onErrorCallback, "Expected top 1–20 and neighbours 1–10.");
                return;
            }
            SdkRequests.Read((transport, id) =>
                transport.Entries(id, leaderboardName, topPlayersCount, competingPlayersCount, includeSelf, pictureSize.ToString()),
                onSuccessCallback, onErrorCallback);
        }
    }
}
