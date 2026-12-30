#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Board = VervePlace.YandexGames.LeaderboardDescriptionResponse;
using Entry = VervePlace.YandexGames.LeaderboardEntryResponse;
using Result = VervePlace.YandexGames.LeaderboardGetEntriesResponse;

namespace VervePlace.YandexGames
{
    internal sealed partial class EditorSimulator
    {
        private readonly Dictionary<string,List<Entry>> _boards = new();
        private readonly Dictionary<string,Queue<double>> _requests = new();
        internal int BoardVersion { get; private set; }

        private void Limit(string method, int count, int seconds)
        {
            if (!_requests.TryGetValue(method, out var times)) _requests[method] = times = new();
            var now = Clock();
            while (times.Count > 0 && times.Peek() <= now - seconds) times.Dequeue();
            if (times.Count >= count) throw new InvalidOperationException("Rate limit: " + method);
            times.Enqueue(now);
        }

        private void RequirePlayer()
        {
            if (!SignedIn) throw new InvalidOperationException("Needs authorization.");
            if (Settings.restrictMethods) throw new InvalidOperationException("Leaderboard method unavailable.");
        }

        private bool IsTime(string name) => Settings.boards.Find(name)?.time ??
            (name == "timeric" || name.EndsWith("Time", StringComparison.OrdinalIgnoreCase));
        private bool Ascending(string name) => Settings.boards.Find(name)?.ascending ??
            (name == "timeric" ? Settings.timericAscending : IsTime(name));

        internal void ResetBoardLimits() => _requests.Clear();
        internal void ForgetBoard(string name) => _boards.Remove(name);

        // Rebuild opponents immediately without losing a score submitted during Play Mode.
        internal void RefreshBoard(SimBoard board, bool resetPlayer = false)
        {
            var rows = board.CreateRows(Settings.language);
            if (!resetPlayer && _boards.TryGetValue(board.name, out var previous))
            {
                rows.RemoveAll(IsPlayer);
                rows.AddRange(previous.Where(IsPlayer));
            }
            _boards[board.name] = rows;
        }

        private static bool IsPlayer(Entry row) => row.player.uniqueID is "local" or "guest";

        private void RequireBoard(string name)
        {
            if (name == Settings.missingLeaderboard || (Settings.boards.configuredOnly && Settings.boards.Find(name) == null))
                throw new InvalidOperationException("404 ()");
        }

        private Board Describe(string name)
        {
            RequireBoard(name);
            var type = IsTime(name) ? "time" : "numeric";
            var ascending = Ascending(name);
            return new Board
            {
                appID = Settings.appId, technicalName = name,
                title = new[] { new Board.Title { locale = Settings.language, name = name } },
                description = new Board.Description
                {
                    type = type, invert_sort_order = ascending, sort_order = ascending ? "ASC" : "DESC",
                    score_format = new Board.Description.ScoreFormat { type = type, options = new() }
                }
            };
        }

        private List<Entry> BoardFor(string name)
        {
            RequireBoard(name);
            if (!_boards.TryGetValue(name, out var table))
            {
                var board = Settings.boards.Find(name);
                if (board != null) table = board.CreateRows(Settings.language);
                else
                {
                    // Legacy fallback for games without explicit mocks.
                    table = new();
                    bool time = IsTime(name);
                    for (int i = 1; i <= 30; i++)
                        table.Add(SimBoard.Row("bot" + i, "Player " + i, time ? 30000 + 1250 * i : 100 - i * 3));
                }
                _boards.Add(name, table);
            }
            return table;
        }

        internal Entry[] Ranked(string name)
        {
            bool time = IsTime(name);
            var rows = BoardFor(name).Where(row => !Settings.hideLeaderboardBots || IsPlayer(row));
            var list = (Ascending(name) ? rows.OrderBy(r => r.score) : rows.OrderByDescending(r => r.score)).ToArray();
            for (int i = 0; i < list.Length; i++)
            {
                var row = list[i];
                row.rank = i + 1;
                row.formattedScore = time
                    ? $"{row.score / 60000:D2}:{row.score / 1000 % 60:D2}.{row.score % 1000:D3}"
                    : row.score.ToString();
                if (IsPlayer(row))
                {
                    SimBoard.SetVisibility(row.player, Settings.name, Settings.privateProfile);
                }
            }
            return list;
        }

        public void Description(int id, string name) =>
            Request(id, "Description", () => JsonUtility.ToJson(Describe(name)));

        public void SetScore(int id, string name, int score, string extra) => Request(id, "SetScore", () =>
        {
            RequirePlayer();
            Limit("setScore", 1, 1);
            var table = BoardFor(name);
            var entry = table.Find(r => r.player.uniqueID == ProfileId);
            if (entry == null)
            {
                entry = new Entry
                {
                    player = new Entry.Player
                    {
                        uniqueID = ProfileId, lang = Settings.language,
                        scopePermissions = new() { avatar = "forbid" }
                    }
                };
                table.Add(entry);
            }
            entry.score = score;
            entry.extraData = extra;
            BoardVersion++;
            return null;
        });

        public void PlayerEntry(int id, string name, string size) => Request(id, "PlayerEntry", () =>
        {
            RequirePlayer();
            Limit("getPlayerEntry", 60, 300);
            var entry = Ranked(name).FirstOrDefault(r => r.player.uniqueID == ProfileId);
            if (entry != null) EditorAvatars.Assign(entry.player, size);
            return entry == null ? "null" : JsonUtility.ToJson(entry);
        });

        public void Entries(int id, string name, int top, int around, bool self, string size) =>
            Request(id, "Entries", () =>
            {
                Limit("getEntries", 20, 300);
                var rows = Ranked(name);
                int user = self && SignedIn ? Array.FindIndex(rows, row => row.player.uniqueID == ProfileId) : -1;
                var entries = rows.Where((_, i) => i < top || (user >= 0 && Math.Abs(i - user) <= around)).ToArray();
                foreach (var row in entries) EditorAvatars.Assign(row.player, size);
                var ranges = new List<Result.Range>();
                if (rows.Length == 0) ranges.Add(new Result.Range { start = 0, size = top });
                foreach (var row in entries)
                {
                    int index = row.rank - 1;
                    var last = ranges.LastOrDefault();
                    if (last == null || last.start + last.size != index)
                        ranges.Add(new Result.Range { start = index, size = 1 });
                    else last.size++;
                }
                return JsonUtility.ToJson(new Result
                {
                    leaderboard = Describe(name), userRank = user + 1,
                    entries = entries, ranges = ranges.ToArray()
                });
            });
    }
}
#endif
