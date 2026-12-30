#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace VervePlace.YandexGames
{
    internal sealed partial class YandexSimulatorWindow
    {
        private static void DrawLeaderboards(VisualElement parent, SimulationSettings config)
        {
            var catalog = config.boards;
            var name = new TextField("Technical name") { name = "new-board" };
            parent.Add(name);
            var actions = Row(parent);
            var selected = catalog.items.FirstOrDefault();
            var numeric = new Button { text = "+ Numeric", style = { flexGrow = 1 } };
            var time = new Button { text = "+ Time (ms)", style = { flexGrow = 1 } };
            var copy = new Button { text = "Copy selected", style = { flexGrow = 1 } };
            actions.Add(numeric);
            actions.Add(time);
            actions.Add(copy);
            var hint = new Label { style = { whiteSpace = WhiteSpace.Normal } };
            parent.Add(hint);
            var presets = new Button { text = "Add missing presets" };
            parent.Add(presets);
            var details = new VisualElement();
            parent.Add(details);
            var fallbackTime = new Toggle("timeric: fastest first") { value = config.timericAscending };
            presets.clicked += () =>
            {
                var existing = catalog.items.Count;
                catalog.AddPresets();
                foreach (var board in catalog.items.Skip(existing)) Sim.RefreshBoard(board);
                catalog.Save();
                selected ??= catalog.items.FirstOrDefault();
                Draw();
            };
            numeric.clicked += () => Add(false);
            time.clicked += () => Add(true);
            copy.clicked += () => Add(false, selected);

            void Validate()
            {
                bool valid = catalog.CanName(name.value);
                numeric.SetEnabled(valid);
                time.SetEnabled(valid);
                copy.SetEnabled(valid && selected != null);
                hint.text = valid ? "" : string.IsNullOrWhiteSpace(name.value)
                    ? "Enter a new name to create or copy a board."
                    : "A board with this name already exists.";
            }
            name.RegisterValueChangedCallback(_ => Validate());

            void Add(bool isTime, SimBoard source = null)
            {
                if (!catalog.CanName(name.value)) return;
                selected = catalog.Add(name.value, isTime, source);
                catalog.Save();
                Sim.RefreshBoard(selected, true);
                name.SetValueWithoutNotify("");
                Draw();
            }

            void Draw()
            {
                details.Clear();
                presets.style.display = catalog.Find("numeric") == null || catalog.Find("timeric") == null
                    ? DisplayStyle.Flex : DisplayStyle.None;
                fallbackTime.style.display = catalog.Find("timeric") == null ? DisplayStyle.Flex : DisplayStyle.None;
                Validate();
                if (selected == null) return;
                var board = selected;
                var picker = new DropdownField("Board", catalog.items.Select(item => item.name).ToList(), board.name)
                    { name = "board-picker" };
                picker.style.marginTop = 8;
                details.Add(picker);
                picker.RegisterValueChangedCallback(e =>
                {
                    selected = catalog.Find(e.newValue);
                    Draw();
                });

                void Remove()
                {
                    if (!EditorUtility.DisplayDialog("Remove mock", $"Remove the local mock for '{board.name}'?",
                            "Remove", "Cancel")) return;
                    catalog.Remove(board);
                    Sim.ForgetBoard(board.name);
                    catalog.Save();
                    selected = catalog.items.FirstOrDefault();
                    Draw();
                }

                DrawBoard(details, board, catalog, Draw, Remove);
            }

            var strict = new Toggle("Configured only (404)") { value = catalog.configuredOnly };
            strict.tooltip = "Return 404 for every technical name outside this list.";
            strict.RegisterValueChangedCallback(e => { catalog.SetConfiguredOnly(e.newValue); catalog.Save(); });
            parent.Add(strict);
            var options = Section(parent, "Simulation options");
            options.value = false;
            fallbackTime.RegisterValueChangedCallback(e => { config.timericAscending = e.newValue; Sim.SaveSettings(); });
            options.Add(fallbackTime);
            ToggleField(options, "Hide sample players", config.hideLeaderboardBots, v => config.hideLeaderboardBots = v);
            EditText(options, "Missing board (404)", config.missingLeaderboard, v => config.missingLeaderboard = v.Trim());
            options.Add(ActionButton("Reset request limits", Sim.ResetBoardLimits));
            Draw();
        }

        private static void DrawBoard(VisualElement parent, SimBoard board, SimBoardCatalog catalog,
            Action redraw, Action remove)
        {
            var preview = new LeaderboardPreview();
            parent.Add(preview);
            void Preview()
            {
                if (Sim.Settings.missingLeaderboard == board.name)
                {
                    preview.ShowError("404 — see Missing board in Simulation options.");
                    return;
                }
                preview.Show(Sim.Ranked(board.name), Sim.Settings.hideLeaderboardBots);
            }

            void Apply(bool resetPlayer = false)
            {
                catalog.Save();
                Sim.RefreshBoard(board, resetPlayer);
                Preview();
            }

            var format = new DropdownField("Format", new() { "Numeric", "Time (ms)" }, board.time ? 1 : 0);
            format.RegisterValueChangedCallback(_ => { board.time = format.index == 1; Apply(); });
            parent.Add(format);
            var order = new DropdownField("Sort order", new() { "Highest first", "Lowest first" }, board.ascending ? 1 : 0);
            order.RegisterValueChangedCallback(_ => { board.ascending = order.index == 1; Apply(); });
            parent.Add(order);
            Number(parent, "Generated players", board.count, v =>
            {
                board.count = Math.Min(v, SimBoard.MaxGenerated);
                Apply();
                return board.count;
            }).tooltip = $"0–{SimBoard.MaxGenerated}. Set 0 for manual players only.";
            IntegerField high = null;
            var low = Number(parent, "Minimum", board.minimum, v =>
            {
                board.minimum = v;
                board.maximum = Math.Max(board.maximum, v);
                high.SetValueWithoutNotify(board.maximum);
                Apply();
                return board.minimum;
            });
            high = Number(parent, "Maximum", board.maximum, v =>
            {
                board.maximum = v;
                board.minimum = Math.Min(board.minimum, v);
                low.SetValueWithoutNotify(board.minimum);
                Apply();
                return board.maximum;
            });
            var random = new Toggle("Random scores") { value = board.randomScores };
            random.RegisterValueChangedCallback(e => { board.randomScores = e.newValue; Apply(); });
            parent.Add(random);
            var privacy = new Toggle("Private profiles") { value = board.privatePlayers };
            privacy.RegisterValueChangedCallback(e => { board.privatePlayers = e.newValue; Apply(); });
            parent.Add(privacy);
            var longNames = new Toggle("Long names") { value = board.longNames };
            longNames.RegisterValueChangedCallback(e => { board.longNames = e.newValue; Apply(); });
            parent.Add(longNames);
            var regenerate = ActionButton("Regenerate players", () =>
            {
                board.Regenerate();
                random.SetValueWithoutNotify(true);
                Apply();
            });
            regenerate.tooltip = "Shuffle generated names and scores. Keep custom players and the current player score.";
            parent.Add(regenerate);
            var seed = new Toggle("Seed local score") { value = board.seedPlayer };
            seed.tooltip = "Use Sign in to test GetPlayerEntry and includeSelf.";
            parent.Add(seed);
            var score = Number(parent, "Local score", board.playerScore, v =>
            {
                board.playerScore = v;
                Apply(true);
                return v;
            });
            score.SetEnabled(seed.value);
            seed.RegisterValueChangedCallback(e =>
            {
                board.seedPlayer = e.newValue;
                score.SetEnabled(e.newValue);
                Apply(true);
            });

            var manual = Section(parent, $"Custom players ({board.players.Count})");
            manual.value = false;
            var list = new VisualElement();
            manual.Add(list);
            void DrawPlayers()
            {
                list.Clear();
                manual.text = $"Custom players ({board.players.Count})";
                foreach (var player in board.players)
                {
                    var fields = Row(list);
                    var playerName = new TextField { value = player.name, tooltip = "Public name", isDelayed = true };
                    playerName.style.flexGrow = 1;
                    playerName.style.width = 108;
                    playerName.RegisterValueChangedCallback(e => { player.name = e.newValue; Apply(); });
                    fields.Add(playerName);
                    var points = Number(fields, "", player.score, v => { player.score = v; Apply(); return v; });
                    points.style.width = 85;
                    points.tooltip = "Score";
                    fields.Add(ActionButton("Remove", () => { board.players.Remove(player); DrawPlayers(); Apply(); }));
                    var hidden = new Toggle("Private profile") { value = player.isPrivate };
                    hidden.RegisterValueChangedCallback(e => { player.isPrivate = e.newValue; Apply(); });
                    list.Add(hidden);
                    var extra = new TextField("Extra data") { value = player.extra, isDelayed = true };
                    extra.RegisterValueChangedCallback(e => { player.extra = e.newValue; Apply(); });
                    list.Add(extra);
                }
            }
            manual.Add(ActionButton("+ Add player", () =>
            {
                board.players.Add(new SimBoard.Player { score = board.maximum });
                DrawPlayers();
                Apply();
            }));
            DrawPlayers();

            var controls = Row(parent);
            controls.Add(ActionButton("Copy name", () => EditorGUIUtility.systemCopyBuffer = board.name));
            controls.Add(ActionButton("Reset score", () => Apply(true)));
            controls.Add(ActionButton("Remove board", remove));
            var rename = new TextField("Rename board") { value = board.name, isDelayed = true };
            rename.RegisterValueChangedCallback(e =>
            {
                if (!catalog.CanName(e.newValue, board))
                {
                    rename.SetValueWithoutNotify(board.name);
                    return;
                }
                if (board.name == e.newValue.Trim()) return;
                Sim.ForgetBoard(board.name);
                catalog.Rename(board, e.newValue);
                Apply(true);
                redraw();
            });
            parent.Add(rename);
            Preview();
            int version = Sim.BoardVersion;
            preview.schedule.Execute(() =>
            {
                if (version == Sim.BoardVersion) return;
                version = Sim.BoardVersion;
                Preview();
            }).Every(250);
        }

        private static IntegerField Number(VisualElement parent, string title, int value, Func<int, int> apply)
        {
            var field = new IntegerField(title) { value = value, isDelayed = true };
            field.RegisterValueChangedCallback(e => field.SetValueWithoutNotify(apply(Math.Max(0, e.newValue))));
            parent.Add(field);
            return field;
        }
    }
}
#endif
