using System;

namespace VervePlace.YandexGames
{
    public static class Feedback
    {
        [Serializable]
        private class Status
        {
            public bool value = false;
            public string reason = "";
        }

        public static void CanReview(Action<bool, string> resultCallback) => CanReview(resultCallback, null);
        public static void CanReview(Action<bool, string> resultCallback, Action<string> onErrorCallback) =>
            SdkRequests.Query<Status>(SdkOperation.CanReview,
                s => resultCallback?.Invoke(s.value, s.reason ?? ""), onErrorCallback);

        public static void RequestReview(Action<bool> resultCallback) => RequestReview(resultCallback, null);
        public static void RequestReview(Action<bool> resultCallback, Action<string> onErrorCallback) =>
            SdkRequests.Call(SdkOperation.Review, result => resultCallback?.Invoke(result == "true"), onErrorCallback);
    }
}
