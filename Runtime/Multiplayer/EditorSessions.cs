#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Xml;
using System.Xml.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Move = VervePlace.YandexGames.MultiplayerSessionsOpponent.Transaction;
using Opponent = VervePlace.YandexGames.MultiplayerSessionsOpponent;
using Range = VervePlace.YandexGames.MultiplayerSessionsInitOptions.MultiplayerSessionsMetaRanges.Meta;

namespace VervePlace.YandexGames
{
    internal sealed partial class EditorSimulator
    {
        private class Replay
        {
            public Opponent rival;
            public int index;
            public long due;
        }

        private readonly List<(string owner, Opponent row)> _sessions = new();
        private readonly List<Replay> _replays = new();
        private readonly List<Move> _moves = new();
        private string _owner;
        private int _turnLimit, _sessionId, _recordedBytes;
        private bool _running, _paused;
        private double _elapsed, _since;

        private double Elapsed => _elapsed + (_running && !_paused ? Clock() - _since : 0);
        private int SessionTime => (int)Math.Round(Elapsed * 1000);

        internal void SetGameplay(bool running)
        {
            _elapsed = Elapsed;
            _since = Clock();
            _running = running;
            Log(running ? "Start" : "Stop");
        }

        internal void SetPlaybackPaused(bool paused)
        {
            _elapsed = Elapsed;
            _since = Clock();
            _paused = paused;
        }

        internal void ClearSessions()
        {
            _sessions.Clear();
            Log("Cleared saved multiplayer sessions");
        }

        private void ResetMultiplayer()
        {
            _running = _paused = false;
            _elapsed = 0;
            _owner = null;
            _sessionId = 0;
            _sessions.Clear();
            _moves.Clear();
            _replays.Clear();
            EditorApplication.playModeStateChanged -= OnPlayState;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                EditorApplication.playModeStateChanged += OnPlayState;
        }

        private void OnPlayState(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.ExitingPlayMode) return;
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= OnPlayState;
            _replays.Clear();
            _queue.Clear();
        }

        private static Opponent Sample(int i) => new()
        {
            id = "demo-" + i,
            player = new() { name = i == 1 ? "Alex" : "Kim" },
            meta = new() { hasMeta1 = true, meta1 = 50 },
            timeline = Enumerable.Range(1, 3).Select(n => new Move
            {
                id = n.ToString(), time = n * (450 + 200 * i),
                hasPayload = true, payloadJson = "{\"x\":" + (i * n) + "}",
                fields = new() { keys = new[] { "x" }, values = new[] { (i * n).ToString() } }
            }).ToArray()
        };

        private string BeginSession(string json, string keys)
        {
            var options = JsonUtility.FromJson<MultiplayerSessionsInitOptions>(json);
            _owner = ProfileId;
            _moves.Clear();
            _recordedBytes = 2;
            _replays.Clear();
            _turnLimit = options.maxOpponentTurnTime;
            _elapsed = 0;
            _since = Clock();
            var candidates = _sessions.Where(s => s.owner != ProfileId).Reverse().Select(s => s.row);
            if (Settings.sampleOpponents) candidates = candidates.Concat(new[] { Sample(1), Sample(2) });
            bool Within(string key, Range range, bool present, int score) =>
                !keys.Contains(key) || (present && score >= range.min && score <= range.max);
            bool Match(Opponent o) =>
                Within("1", options.meta.meta1, o.meta.hasMeta1, o.meta.meta1) &&
                Within("2", options.meta.meta2, o.meta.hasMeta2, o.meta.meta2) &&
                Within("3", options.meta.meta3, o.meta.hasMeta3, o.meta.meta3);
            var rows = keys.Length == 0 || options.count == 0 ? Array.Empty<Opponent>()
                : candidates.Where(Match).Take(options.count).ToArray();
            if (options.isEventBased)
                foreach (var row in rows)
                    _replays.Add(new Replay { rival = row, due = row.timeline.Length == 0 ? 0 : Delay(row.timeline[0].time) });
            return JsonUtility.ToJson(new Multiplayer.Result { opponents = rows });
        }

        // In the Editor there is no JS bridge. Use the built-in JSON reader to mirror sessionMoves
        // for typed commits without using reflection on game classes or adding a player dependency.
        private static SdkMap<string> ScalarFields(string json)
        {
            using var reader = JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(json), XmlDictionaryReaderQuotas.Max);
            var fields = XElement.Load(reader, LoadOptions.PreserveWhitespace).Elements()
                .Where(e => (string)e.Attribute("type") is "string" or "number" or "boolean").ToArray();
            return new SdkMap<string>
            {
                keys = fields.Select(e => (string)e.Attribute("item") ?? e.Name.LocalName).ToArray(),
                values = fields.Select(e => e.Value).ToArray()
            };
        }

        private string RecordMove(string json, string format, int time)
        {
            if (_owner != ProfileId) throw new InvalidOperationException("Initialize with the current profile.");
            SdkMap<string> fields;
            if (format == "map")
            {
                fields = JsonUtility.FromJson<SdkMap<string>>(json);
                using var buffer = new MemoryStream();
                var writer = new DataContractJsonSerializer(typeof(Dictionary<string, string>),
                    new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });
                writer.WriteObject(buffer, fields.ToDictionary());
                json = Encoding.UTF8.GetString(buffer.ToArray());
            }
            else fields = ScalarFields(json);
            var move = new Move
            {
                id = (_moves.Count + 1).ToString(), time = time,
                hasPayload = true, payloadJson = json, fields = fields
            };
            // Count the UTF-8 envelope and raw JSON, without double-escaping the stored payload.
            int bytes = Encoding.UTF8.GetByteCount($"{{\"id\":\"{move.id}\",\"time\":{time},\"payload\":{json}}}") +
                (_moves.Count == 0 ? 0 : 1);
            if (bytes > Multiplayer.Limit - _recordedBytes) throw new InvalidOperationException("Session exceeds 200 KiB.");
            _moves.Add(move);
            _recordedBytes += bytes;
            return null;
        }

        private string StoreSession(string json, string keys)
        {
            if (_owner != ProfileId) throw new InvalidOperationException("Initialize with the current profile.");
            if (_recordedBytes + Encoding.UTF8.GetByteCount(json) > Multiplayer.Limit)
                throw new InvalidOperationException("Session exceeds 200 KiB.");
            var meta = JsonUtility.FromJson<Opponent.Meta>(json);
            meta.hasMeta1 = keys.Contains("1");
            meta.hasMeta2 = keys.Contains("2");
            meta.hasMeta3 = keys.Contains("3");
            _sessions.Add((_owner, new Opponent
            {
                id = "session-" + ++_sessionId, meta = meta,
                player = new() { name = Settings.privateProfile ? "" : SignedIn ? Settings.name : "Guest" },
                timeline = _moves.ToArray()
            }));
            _owner = null;
            return JsonUtility.ToJson(new CallbackBaseMessageData { status = "ok", rawJson = "null" });
        }

        private int Delay(int gap) => _turnLimit == 0 ? gap : Math.Min(gap, _turnLimit);

        private void TickPlayback()
        {
            if (!_running || _paused || _replays.Count == 0) return;
            int now = SessionTime;
            foreach (var replay in _replays.ToArray())
            {
                var moves = replay.rival.timeline;
                int start = replay.index;
                while (replay.index < moves.Length && replay.due <= now)
                {
                    if (++replay.index < moves.Length)
                        replay.due += Delay(moves[replay.index].time - moves[replay.index - 1].time);
                }
                if (replay.index > start)
                {
                    var batch = moves.Skip(start).Take(replay.index - start).ToArray();
                    // A consumer may mutate the delivered objects. Keep stored history independent.
                    Multiplayer.Replay(replay.rival.id, batch.Select(m => new Move
                    {
                        id = m.id, time = m.time, hasPayload = m.hasPayload, payloadJson = m.payloadJson, fields = m.fields
                    }).ToArray());
                }
                if (replay.index == moves.Length && _replays.Remove(replay))
                    Multiplayer.Replay(replay.rival.id, null);
                if (!_running || _paused) break;
            }
        }
    }
}
#endif
