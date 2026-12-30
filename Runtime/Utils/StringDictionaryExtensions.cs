using System;
using System.Collections.Generic;
using System.Globalization;

namespace VervePlace.YandexGames
{
    /// <summary>Reads invariant string values from multiplayer moves or Remote Config flags.</summary>
    public static class StringDictionaryExtensions
    {
        public static string GetString(this IReadOnlyDictionary<string, string> data, string key, string defaultValue = "") =>
            data != null && key != null && data.TryGetValue(key, out string value) && value != null ? value : defaultValue;

        public static int GetInt(this IReadOnlyDictionary<string, string> data, string key, int defaultValue = 0) =>
            int.TryParse(data.GetString(key, null), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
                ? value : defaultValue;

        public static float GetFloat(this IReadOnlyDictionary<string, string> data, string key, float defaultValue = 0) =>
            float.TryParse(data.GetString(key, null), NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
                && float.IsFinite(value) ? value : defaultValue;

        public static bool GetBool(this IReadOnlyDictionary<string, string> data, string key, bool defaultValue = false) =>
            bool.TryParse(data.GetString(key, null), out bool value) ? value : defaultValue;

        /// <summary>Supports strings, booleans, numeric primitives and enums. Invalid or missing values use the fallback.</summary>
        public static T Get<T>(this IReadOnlyDictionary<string, string> data, string key, T defaultValue = default)
        {
            string text = data.GetString(key, null);
            if (text == null) return defaultValue;
            var type = typeof(T);
            var culture = CultureInfo.InvariantCulture;
            if (type.IsEnum)
                return Enum.TryParse(type, text, true, out object item) && Enum.IsDefined(type, item)
                    ? (T)item : defaultValue;

            object value = Type.GetTypeCode(type) switch
            {
                TypeCode.String => text,
                TypeCode.Boolean when bool.TryParse(text, out var flag) => flag,
                TypeCode.Int32 when int.TryParse(text, NumberStyles.Integer, culture, out var i) => i,
                TypeCode.Single when float.TryParse(text, NumberStyles.Float, culture, out var f) && float.IsFinite(f) => f,
                TypeCode.Double when double.TryParse(text, NumberStyles.Float, culture, out var d) && double.IsFinite(d) => d,
                TypeCode.Decimal when decimal.TryParse(text, NumberStyles.Float, culture, out var m) => m,
                TypeCode.Int64 when long.TryParse(text, NumberStyles.Integer, culture, out var l) => l,
                TypeCode.UInt64 when ulong.TryParse(text, NumberStyles.Integer, culture, out var ul) => ul,
                TypeCode.UInt32 when uint.TryParse(text, NumberStyles.Integer, culture, out var ui) => ui,
                TypeCode.Int16 when short.TryParse(text, NumberStyles.Integer, culture, out var s) => s,
                TypeCode.UInt16 when ushort.TryParse(text, NumberStyles.Integer, culture, out var us) => us,
                TypeCode.Byte when byte.TryParse(text, NumberStyles.Integer, culture, out var b) => b,
                TypeCode.SByte when sbyte.TryParse(text, NumberStyles.Integer, culture, out var sb) => sb,
                _ => defaultValue
            };
            return (T)value;
        }
    }
}
