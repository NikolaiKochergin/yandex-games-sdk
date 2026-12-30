#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Entry = VervePlace.YandexGames.LeaderboardEntryResponse;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("VervePlace.YandexGames.Samples.Playtesting")]

namespace VervePlace.YandexGames
{
    [Serializable]
    internal sealed class SimBoardCatalog
    {
        private static string Key => "VervePlace.YandexGames.Leaderboards." + Application.dataPath;
        public List<SimBoard> items = new();
        public bool configuredOnly;
        public bool presetsInitialized;
        internal event Action NamesChanged;

        internal void SetConfiguredOnly(bool value)
        {
            configuredOnly = value;
            NamesChanged?.Invoke();
        }

        internal SimBoard Find(string name) => items.Find(board => board.name == name);

        internal static SimBoardCatalog Load()
        {
            var json = EditorPrefs.GetString(Key, "");
            try
            {
                var catalog = FromJson(json);
                if (!json.Contains("\"presetsInitialized\"")) catalog.Save();
                return catalog;
            }
            catch (ArgumentException ex)
            {
                Debug.LogWarning($"Cannot load local leaderboard mocks: {ex.Message}");
                return FromJson("");
            }
        }

        internal static SimBoardCatalog FromJson(string json)
        {
            var catalog = string.IsNullOrEmpty(json) ? new SimBoardCatalog() : JsonUtility.FromJson<SimBoardCatalog>(json) ?? new();
            if (!catalog.presetsInitialized && catalog.items.Count == 0 && !catalog.configuredOnly)
                catalog.AddPresets();
            catalog.presetsInitialized = true;
            return catalog;
        }

        internal void AddPresets()
        {
            if (Find("numeric") == null) Add("numeric", false).Regenerate();
            if (Find("timeric") == null) Add("timeric", true).Regenerate();
            presetsInitialized = true;
        }

        internal void Save() => EditorPrefs.SetString(Key, JsonUtility.ToJson(this));

        internal bool CanName(string name, SimBoard current = null)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            var other = Find(name.Trim());
            return other == null || current == other;
        }

        internal SimBoard Add(string name, bool time, SimBoard copy = null)
        {
            if (!CanName(name)) throw new ArgumentException("Enter a unique technical name.");
            var board = copy == null ? new SimBoard
            {
                time = time, ascending = time, minimum = time ? 30000 : 100, maximum = time ? 120000 : 10000,
                seed = SimBoard.NewSeed(), privatePlayers = true, longNames = true
            } : JsonUtility.FromJson<SimBoard>(JsonUtility.ToJson(copy));
            board.name = name.Trim();
            items.Add(board);
            NamesChanged?.Invoke();
            return board;
        }

        internal void Rename(SimBoard board, string name)
        {
            if (!CanName(name, board)) throw new ArgumentException("Enter a unique technical name.");
            board.name = name.Trim();
            NamesChanged?.Invoke();
        }

        internal void Remove(SimBoard board)
        {
            if (items.Remove(board)) NamesChanged?.Invoke();
        }
    }

    [Serializable]
    internal sealed class SimBoard
    {
        [Serializable]
        internal sealed class Player
        {
            public string name = "Player", extra = "";
            public int score;
            public bool isPrivate;
        }

        internal const int MaxGenerated = 500;
        public string name;
        public bool time, ascending, seedPlayer;
        public bool privatePlayers, longNames, randomScores;
        public int seed;
        public int count = 30, minimum, maximum, playerScore;
        public List<Player> players = new();

        private static readonly string[] Names =
        {
            "Luna", "Макс", "Kiwi", "Даша", "TurboFox", "Sky Runner", "Leo", "Саша",
            "Nora", "Mango", "Alex_007", "Алиса", "Raven", "Night Owl", "Sunny", "Тимур"
        };

        private static readonly string[] Suffixes =
            { "Fox", "Wave", "Star", "Rush", "Mix", "Beat", "Pro", "Zen", "Cat", "Jet", "Sky", "Max" };

        internal static int NewSeed() => Guid.NewGuid().GetHashCode() & int.MaxValue;

        internal void Regenerate()
        {
            seed = NewSeed();
            randomScores = true;
        }

        internal static Entry Row(string id, string name, int score, string extra = "") => new()
        {
            score = score, extraData = extra,
            player = new Entry.Player
            {
                uniqueID = id, publicName = name, lang = "en",
                scopePermissions = new() { public_Name = "allow", avatar = "allow" }
            }
        };

        internal static void SetVisibility(Entry.Player player, string name, bool hidden)
        {
            player.publicName = hidden ? "" : name;
            player.scopePermissions.public_Name = player.scopePermissions.avatar = hidden ? "forbid" : "allow";
            if (hidden) player.profilePicture = player.profilePictureSrcSet = "";
        }

        internal List<Entry> CreateRows(string language)
        {
            var rows = new List<Entry>();
            int size = Mathf.Clamp(count, 0, MaxGenerated);
            var random = new System.Random(seed);
            for (int i = 0; i < size; i++)
            {
                int score = randomScores
                    ? minimum + (int)(random.NextDouble() * (maximum - (long)minimum + 1))
                    : minimum + (int)((long)(maximum - minimum) * i / Math.Max(1, size - 1));
                var nickname = Names[random.Next(Names.Length)] + Suffixes[random.Next(Suffixes.Length)] +
                    random.Next(10, 100);
                rows.Add(Row("bot" + (i + 1), nickname, score));
            }
            // Put both layout cases near the top even when the game requests just five rows.
            if (longNames || privatePlayers)
            {
                var ranked = (ascending ? rows.OrderBy(r => r.score) : rows.OrderByDescending(r => r.score)).ToArray();
                for (int i = 0; i < ranked.Length; i++)
                {
                    var player = ranked[i].player;
                    if (longNames && i % 10 == 1) player.publicName += "_Чемпион_Северной_Галактики";
                    if (privatePlayers && i % 10 == 2) SetVisibility(player, "", true);
                }
            }
            for (int i = 0; i < players.Count; i++)
            {
                var player = players[i];
                var row = Row("custom" + (i + 1), player.name, player.score, player.extra);
                if (player.isPrivate) SetVisibility(row.player, "", true);
                rows.Add(row);
            }
            if (seedPlayer)
            {
                var local = Row("local", "", playerScore);
                local.player.lang = language;
                rows.Add(local);
            }
            return rows;
        }
    }
}
#endif
