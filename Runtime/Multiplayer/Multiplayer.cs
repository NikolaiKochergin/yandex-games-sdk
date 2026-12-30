using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using AOT;
using UnityEngine;
using Move = VervePlace.YandexGames.MultiplayerSessionsOpponent.Transaction;
using Opponent = VervePlace.YandexGames.MultiplayerSessionsOpponent;

namespace VervePlace.YandexGames
{
    public static class Multiplayer
    {
        public static event Action<string, Move[]> Transactions;
        public static event Action<string> Finished;
        public static event Action<string> PlaybackError;

        [Serializable] internal class Result { public Opponent[] opponents; }
        [Serializable] private class Packet
        {
            public string opponentId = "", message = "";
            public Move[] transactions = null;
        }

        internal const int Limit = 200 * 1024;
        private static readonly HashSet<string> Playing = new();
        private static readonly List<(int kind, Packet packet)> Early = new();
        private static bool s_loading, s_recording, s_uploading;
        private static int s_bytes, s_pending;
        private static Action<string> s_deferredPush;
        private static string s_commitError;

        internal static void InvalidatePlayer()
        {
            // Keep callbacks and pending request counters intact until their replies arrive.
            s_recording = false;
            Playing.Clear();
            Early.Clear();
        }

        internal static void Reset()
        {
            Transactions = null;
            Finished = PlaybackError = null;
            s_loading = s_recording = s_uploading = false;
            s_pending = s_bytes = 0;
            s_deferredPush = null;
            s_commitError = null;
            Playing.Clear();
            Early.Clear();
        }

        // Compatibility with the original single-opponent callback. Empty selection returns null.
        public static void Initialize(MultiplayerSessionsInitOptions options, Action<Opponent> onSuccessCallback = null,
            Action<string> onErrorCallback = null) =>
            InitializeSessions(options, rows => onSuccessCallback?.Invoke(rows.Length == 0 ? null : rows[0]), onErrorCallback);

        public static void InitializeSessions(MultiplayerSessionsInitOptions options, Action<Opponent[]> onSuccessCallback = null,
            Action<string> onErrorCallback = null)
        {
            if (s_loading || s_pending > 0 || s_uploading)
            {
                SdkRequests.Fail(onErrorCallback, "Multiplayer request already in progress.");
                return;
            }
            options ??= new();
            if (options.count < 0 || options.count > 10 || options.maxOpponentTurnTime < 0)
            {
                SdkRequests.Fail(onErrorCallback, "Expected count 0..10 and a non-negative turn time.");
                return;
            }
            var meta = options.meta;
            var ranges = new[] { meta?.meta1, meta?.meta2, meta?.meta3 };
            string keys = "";
            for (int i = 0; i < ranges.Length; ++i)
            {
                var range = ranges[i];
                if (range == null) continue;
                if (range.min > range.max)
                {
                    SdkRequests.Fail(onErrorCallback, "Minimum exceeds maximum for meta" + (i + 1));
                    return;
                }
                keys += i + 1;
            }
            bool events = options.isEventBased && options.count > 0 && keys.Length > 0;
            Playing.Clear();
            Early.Clear();
            s_loading = true;
            s_recording = false;
            void Fail(string reason)
            {
                s_loading = false;
                Early.Clear();
                SdkRequests.Fail(onErrorCallback, reason);
            }
#if UNITY_WEBGL && !UNITY_EDITOR
            RegisterSessionEvents(Receive);
#endif
            SdkRequests.Query<Result>(SdkOperation.SessionInit, result =>
            {
                if (result?.opponents == null) { Fail("Missing multiplayer sessions."); return; }
                s_loading = false;
                s_recording = true;
                s_bytes = 0;
                s_commitError = null;
                if (events)
                    foreach (var row in result.opponents) Playing.Add(row.id);
                var queued = Early.ToArray();
                Early.Clear();
                onSuccessCallback?.Invoke(result.opponents);
                foreach (var item in queued) Dispatch(item.kind, item.packet);
            }, Fail, JsonUtility.ToJson(options), keys);
        }

        public static void Commit(MultiplayerSessionsCommitPayload commitPayload, Action<string> onErrorCallback = null) =>
            Commit<MultiplayerSessionsCommitPayload>(commitPayload, onErrorCallback);

        public static void Commit(IReadOnlyDictionary<string, string> commitPayload, Action<string> onErrorCallback = null)
        {
            if (commitPayload == null)
            {
                SdkRequests.Fail(onErrorCallback, "Expected a payload dictionary.");
                return;
            }
            foreach (var pair in commitPayload)
            {
                if (string.IsNullOrEmpty(pair.Key) || pair.Value == null)
                {
                    SdkRequests.Fail(onErrorCallback, "Payload keys must be non-empty and values must be strings.");
                    return;
                }
            }
            // The keys/values wrapper stays inside the bridge. Only the object counts towards the limit.
            string json = SdkMap<string>.Encode(commitPayload);
            int bytes = Encoding.UTF8.GetByteCount(json) - "{\"keys\":[],\"values\":[]}".Length +
                (commitPayload.Count == 0 ? 2 : 3);
            SendCommit(json, "map", bytes, onErrorCallback);
        }

        // A concrete Dictionary binds to this generic overload before the interface overload.
        public static void Commit<T>(T commitPayload, Action<string> onErrorCallback = null)
        {
            if (commitPayload is IReadOnlyDictionary<string, string> map)
            {
                Commit(map, onErrorCallback);
                return;
            }
            if (commitPayload == null || commitPayload is string || commitPayload is System.Collections.IEnumerable ||
                commitPayload.GetType().IsPrimitive)
            {
                SdkRequests.Fail(onErrorCallback, "Expected a serializable payload object.");
                return;
            }
            string json;
            try { json = JsonUtility.ToJson(commitPayload); }
            catch (Exception ex) { SdkRequests.Fail(onErrorCallback, ex.Message); return; }
            SendCommit(json, "", Encoding.UTF8.GetByteCount(json), onErrorCallback);
        }

        private static void SendCommit(string json, string format, int size, Action<string> onErrorCallback)
        {
            if (!s_recording || s_uploading)
            {
                SdkRequests.Fail(onErrorCallback, "Initialize a recording before commit.");
                return;
            }
            if (size > Limit - s_bytes)
            {
                SdkRequests.Fail(onErrorCallback, "Session exceeds 200 KiB.");
                return;
            }
            s_bytes += size;
            ++s_pending;
            void Done(string error)
            {
                if (error != null)
                {
                    s_bytes -= size;
                    if (s_uploading) s_commitError ??= error;
                }
                if (--s_pending == 0 && s_deferredPush != null)
                {
                    var push = s_deferredPush;
                    s_deferredPush = null;
                    push(s_commitError);
                }
                if (error != null) SdkRequests.Fail(onErrorCallback, error);
            }
            SdkRequests.Call(SdkOperation.SessionCommit, _ => Done(null), Done, json, format);
        }

        public static void Push(MultiplayerSessionsMeta meta, Action<CallbackBaseMessageData> onSuccessCallback = null,
            Action<string> onErrorCallback = null)
        {
            string json = (meta ?? new()).ToJson(out string keys);
            if (keys.Length == 0 || !s_recording || s_uploading)
            {
                SdkRequests.Fail(onErrorCallback, "Push requires an active recording and at least one meta field.");
                return;
            }
            s_uploading = true;
            s_commitError = null;
            void Fail(string message)
            {
                s_uploading = false;
                SdkRequests.Fail(onErrorCallback, message);
            }
            void Upload(string error)
            {
                if (error != null) { Fail(error); return; }
                SdkRequests.Query<CallbackBaseMessageData>(SdkOperation.SessionPush, response =>
                {
                    s_recording = s_uploading = false;
                    onSuccessCallback?.Invoke(response);
                }, Fail, json, keys);
            }
            if (s_pending == 0) Upload(null);
            else s_deferredPush = Upload;
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void RegisterSessionEvents(Action<int, string> callback);
#endif
        [MonoPInvokeCallback(typeof(Action<int, string>))]
        internal static void Receive(int kind, string json)
        {
            try
            {
                var packet = JsonUtility.FromJson<Packet>(json);
                if (s_loading) Early.Add((kind, packet));
                else Dispatch(kind, packet);
            }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        internal static void Replay(string id, Move[] moves) =>
            Dispatch(moves == null ? 1 : 0, new Packet { opponentId = id, transactions = moves });

        private static void Dispatch(int kind, Packet packet)
        {
            string id = packet.opponentId;
            if (kind == 2) SdkRequests.Fail(PlaybackError, packet.message);
            else if (kind == 1 && Playing.Remove(id)) Finished?.Invoke(id);
            else if (kind == 0 && Playing.Contains(id)) Transactions?.Invoke(id, packet.transactions);
        }
    }
}
