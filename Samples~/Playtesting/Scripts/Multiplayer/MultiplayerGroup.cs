using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Move = VervePlace.YandexGames.MultiplayerSessionsOpponent.Transaction;

namespace VervePlace.YandexGames.Samples
{
    public class MultiplayerGroup : MonoBehaviour
    {
        [SerializeField] private TMP_Text _multiplayerInfoText;
        [SerializeField] private Toggle _eventBasedToggle;
        private readonly Queue<string> _lines = new();
        [SerializeField] private TMP_InputField _payloadInput;
        private bool _events, _loading, _started;
        private ScrollRect _history;
        private bool _scrollToEnd;

        private void OnEnable()
        {
            _history = _multiplayerInfoText.GetComponentInParent<ScrollRect>();
            _multiplayerInfoText.richText = false;
            _multiplayerInfoText.fontSize = 32;
            Multiplayer.Transactions += ShowMoves;
            Multiplayer.Finished += ShowFinish;
            Multiplayer.PlaybackError += OnErrorCallback;
        }

        private void OnDisable()
        {
            Multiplayer.Transactions -= ShowMoves;
            Multiplayer.Finished -= ShowFinish;
            Multiplayer.PlaybackError -= OnErrorCallback;
        }

        public void OnInitializeButtonClicked()
        {
            if (_loading) return;
            _loading = true;
            _events = _eventBasedToggle.isOn;
            var options = new MultiplayerSessionsInitOptions
            {
                count = 2,
                isEventBased = _events,
                maxOpponentTurnTime = 1500,
                meta = new() { meta1 = new() { min = 0, max = 1000 } }
            };
            _lines.Clear();
            Write("Loading sessions...");
            // The platform starts a new replay on the next GameplayAPI.start transition.
            if (_started)
            {
                GameplayMarkup.GameStop();
                _started = false;
            }
            Multiplayer.InitializeSessions(options, OnLoaded, error =>
            {
                _loading = false;
                OnErrorCallback(error);
            });
        }

        private void OnLoaded(MultiplayerSessionsOpponent[] opponents)
        {
            if (!this) return;
            _loading = false;
            _lines.Clear();
            Write((_events ? "Events" : "Manual") + " | Rivals: " + opponents.Length);
            foreach (var row in opponents)
            {
                Write($"{row.id} | {row.player?.name} | {row.timeline.Length} moves");
                if (_events) continue;
                ShowMoves(row.id, row.timeline);
                ShowFinish(row.id);
            }
            GameplayMarkup.GameStart();
            _started = true;
        }

        private void ShowMoves(string id, Move[] moves)
        {
            foreach (var move in moves)
            {
                string text = move.hasPayload ? move.payloadJson : "(empty)";
                if (move.payload.Count > 0)
                {
                    var fields = new List<string>();
                    foreach (var field in move.payload) fields.Add(field.Key + "=" + field.Value);
                    text = string.Join(", ", fields);
                }
                Write($"{id} +{move.time}ms  " + text);
            }
        }

        private void ShowFinish(string id) => Write(id + " finished");

        public void OnCommitButtonClicked()
        {
            var payload = new Dictionary<string, string>();
            foreach (var line in _payloadInput.text.Split('\n'))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                int equals = line.IndexOf('=');
                string key = equals > 0 ? line.Substring(0, equals).Trim() : "";
                if (key.Length == 0 || !payload.TryAdd(key, line.Substring(equals + 1).Trim()))
                {
                    OnErrorCallback("Use a unique key=value on each line.");
                    return;
                }
            }
            if (payload.Count == 0)
            {
                OnErrorCallback("Enter a key=value pair before Commit.");
                return;
            }
            Write("Commit " + string.Join(", ", payload.Keys));
            Multiplayer.Commit(payload, OnErrorCallback);
        }

        public void OnPushButtonClicked() =>
            Multiplayer.Push(new() { meta1 = 50 }, result => Write("Push: " + result.status), OnErrorCallback);

        private void OnErrorCallback(string error) => Write("Error: " + error);

        private void Write(string line)
        {
            if (!this) return;
            if (_lines.Count >= 16) _lines.Dequeue();
            _lines.Enqueue(line.Length > 120 ? line.Substring(0, 117) + "..." : line);
            _multiplayerInfoText.text = string.Join("\n", _lines);
            _scrollToEnd = true;
        }

        private void LateUpdate()
        {
            if (!_scrollToEnd || !_history) return;
            _scrollToEnd = false;
            Canvas.ForceUpdateCanvases();
            _history.verticalNormalizedPosition = 0;
        }
    }
}
