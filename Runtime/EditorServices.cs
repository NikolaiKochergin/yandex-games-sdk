#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using UnityEditor;
using UnityEngine;

namespace VervePlace.YandexGames
{
    internal enum SimPayment { Success, Cancel, Error }

    internal sealed partial class EditorSimulator
    {
        private readonly Dictionary<string, Dictionary<string, int>> _stats = new();
        private bool _reviewed, _installed;
        internal string ClipboardText { get; private set; }
        internal IReadOnlyDictionary<string, string> ClientFeatures { get; private set; }

        private void ResetServices()
        {
            _stats.Clear();
            _reviewed = _installed = false;
            ClipboardText = "";
            ClientFeatures = null;
        }

        internal void Back()
        {
            if (!YandexGamesSDK.IsInitialized || !DeviceInfo.isTV) return;
            Log("History Back");
            YandexGamesSDK.PlatformEvent(2);
        }

        private static XElement ReadSave(string json)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            if (bytes.Length > 200 * 1024) throw new ArgumentException("Save exceeds 200 KB.");
            using var reader = JsonReaderWriterFactory.CreateJsonReader(bytes, XmlDictionaryReaderQuotas.Max);
            var root = XElement.Load(reader, LoadOptions.PreserveWhitespace);
            if ((string)root.Attribute("type") != "object") throw new ArgumentException("Expected a JSON object.");
            return root;
        }

        // Match JSON.stringify(value) for each selected top-level field, including nested data.
        private static string FieldJson(XElement field)
        {
            using var buffer = new MemoryStream();
            using (var writer = JsonReaderWriterFactory.CreateJsonWriter(buffer, Encoding.UTF8, false))
            {
                var root = new XElement("root", field.Attribute("type"), field.Nodes());
                root.WriteTo(writer);
            }
            return Encoding.UTF8.GetString(buffer.ToArray());
        }

        private static string SelectKeys<T>(Dictionary<string,T> data, string selection)
        {
            var keys = JsonUtility.FromJson<SdkMap<T>>(selection).keys;
            if (keys.Length == 0) return SdkMap<T>.Encode(data);
            return SdkMap<T>.Encode(keys.Where(data.ContainsKey).ToDictionary(key => key, key => data[key]));
        }

        private string Statistics(SdkOperation operation, string value)
        {
            if (!_stats.TryGetValue(ProfileId, out var current)) current = new();
            if (operation == SdkOperation.GetStats) return SelectKeys(current, value);

            var changes = JsonUtility.FromJson<SdkMap<int>>(value).ToDictionary();
            bool increment = operation == SdkOperation.Increment;
            var updated = increment ? new Dictionary<string, int>(current) : new Dictionary<string, int>();
            foreach (var key in changes.Keys.ToArray())
            {
                if (string.IsNullOrEmpty(key)) throw new ArgumentException("Invalid key.");
                updated.TryGetValue(key, out int previous);
                updated[key] = changes[key] = checked(previous + changes[key]);
            }
            using var bytes = new MemoryStream();
            var serializer = new DataContractJsonSerializer(typeof(Dictionary<string, int>),
                new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });
            serializer.WriteObject(bytes, updated);
            if (bytes.Length > 10 * 1024) throw new ArgumentException("Stats exceed 10 KB.");
            _stats[ProfileId] = updated;
            return increment ? SdkMap<int>.Encode(changes) : null;
        }

        private string Flags(string value, string option)
        {
            var flags = JsonUtility.FromJson<SdkMap<string>>(value).ToDictionary();
            ClientFeatures = JsonUtility.FromJson<SdkMap<string>>(option).ToDictionary();
            foreach (var pair in Settings.remoteFlags.Split(';'))
            {
                if (string.IsNullOrWhiteSpace(pair)) continue;
                int index = pair.IndexOf('=');
                if (index < 1 || string.IsNullOrWhiteSpace(pair.Substring(0, index)))
                    throw new ArgumentException("Expected flag=value.");
                flags[pair.Substring(0, index).Trim()] = pair.Substring(index + 1);
            }
            Log($"Flags: {flags.Count}, client features: {ClientFeatures.Count}");
            return SdkMap<string>.Encode(flags);
        }

        // SessionState survives Play Mode restarts but never leaves this Editor session.
        private string PurchaseKey => SettingsKey + Application.dataPath + "." + Settings.appId + "." + ProfileId + ".purchases";

        private string Payments(SdkOperation operation, string value, string option)
        {
            if (operation == SdkOperation.Warmup) return null;
            if (operation == SdkOperation.Catalog)
                return JsonUtility.ToJson(new CatalogProductsResponse { products = new[]
                {
                    new CatalogProduct { id = "coins", title = "100 coins", description = "Editor test purchase",
                        price = "10 YAN", priceCurrencyCode = "YAN", priceValue = "10",
                        imageURI = "sim://coins", priceCurrencyImage = "sim://currency" }
                } });

            var pending = JsonUtility.FromJson<PurchasedProductsResponse>(
                SessionState.GetString(PurchaseKey, "{\"products\":[]}")).products.ToList();
            string Snapshot() => JsonUtility.ToJson(new PurchasedProductsResponse { products = pending.ToArray() });
            const string fake = "{\"signature\":\"SIMULATED-UNVERIFIABLE-RECEIPT\"}";
            switch (operation)
            {
                case SdkOperation.Purchases: return Snapshot();
                case SdkOperation.PurchasesSigned: return fake;
                case SdkOperation.Consume:
                    if (pending.RemoveAll(p => p.purchaseToken == value) != 1)
                        throw new InvalidOperationException("Unknown or already consumed purchase.");
                    SessionState.SetString(PurchaseKey, Snapshot());
                    return null;
                case SdkOperation.Purchase:
                case SdkOperation.PurchaseSigned:
                    if (value != "coins") throw new ArgumentException("Unknown product.");
                    if (Settings.payment == SimPayment.Cancel) throw new OperationCanceledException("Purchase cancelled.");
                    if (Settings.payment == SimPayment.Error) throw new InvalidOperationException("Purchase failed.");
                    var product = new PurchasedProduct { productID = value, developerPayload = option,
                        purchaseToken = "mock-" + Guid.NewGuid().ToString("N") };
                    pending.Add(product);
                    SessionState.SetString(PurchaseKey, Snapshot());
                    return operation == SdkOperation.PurchaseSigned ? fake : JsonUtility.ToJson(product);
                default: throw new NotSupportedException(operation.ToString());
            }
        }

        private string SimulateService(SdkOperation operation, string value, string option)
        {
            string save = _saves.TryGetValue(ProfileId, out var data) ? data : "{}";
            switch (operation)
            {
                case SdkOperation.RefreshPlayer: return null;
                case SdkOperation.Save:
                    ReadSave(value);
                    _saves[ProfileId] = value;
                    Log(option == "flush" ? "Save (flush)" : "Save (queued)");
                    return null;
                case SdkOperation.Load: return save;
                case SdkOperation.Keys:
                    var fields = new Dictionary<string, string>();
                    foreach (var field in ReadSave(save).Elements())
                        fields[(string)field.Attribute("item") ?? field.Name.LocalName] = FieldJson(field);
                    return SelectKeys(fields, value);
                case SdkOperation.GetStats:
                case SdkOperation.SetStats:
                case SdkOperation.Increment: return Statistics(operation, value);
                case SdkOperation.Flags: return Flags(value, option);
                case SdkOperation.Clipboard:
                    ClipboardText = value;
                    return null;
                case SdkOperation.CanReview:
                    if (_reviewed) return "{\"value\":false,\"reason\":\"REVIEW_ALREADY_REQUESTED\"}";
                    return Settings.reviewAvailable ? "{\"value\":true}" : "{\"value\":false,\"reason\":\"REVIEW_NOT_AVAILABLE\"}";
                case SdkOperation.Review:
                    if (_reviewed || !Settings.reviewAvailable) throw new InvalidOperationException("Review unavailable.");
                    _reviewed = true;
                    return Settings.sendReview ? "true" : "false";
                case SdkOperation.CanShortcut: return Settings.shortcutAvailable && !_installed ? "true" : "false";
                case SdkOperation.Shortcut:
                    if (_installed || !Settings.shortcutAvailable) throw new InvalidOperationException("Shortcut unavailable.");
                    _installed = Settings.acceptShortcut;
                    return _installed ? "true" : "false";
                case SdkOperation.Games:
                case SdkOperation.Game:
                    var game = new GameInfo { appID = 100001, appIDString = "00100001", title = "Editor game",
                        url = "https://example.invalid/game", coverURL = "sim://cover", iconURL = "sim://icon" };
                    if (operation == SdkOperation.Games)
                        return JsonUtility.ToJson(new AllGameInfosResponse { developerURL = "https://example.invalid/",
                            games = Settings.gameAvailable ? new[] { game } : Array.Empty<GameInfo>() });
                    return Settings.gameAvailable && long.TryParse(value, out var id) && id == game.appID
                        ? JsonUtility.ToJson(new GameInfoResponse { game = game, isAvailable = true })
                        : "{\"isAvailable\":false}";
                default: return Payments(operation, value, option);
            }
        }
    }
}
#endif
