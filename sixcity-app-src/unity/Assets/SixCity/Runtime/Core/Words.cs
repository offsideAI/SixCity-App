using System;
using System.Collections.Generic;
using UnityEngine;

namespace SixCity.Core
{
    /// <summary>All text the player sees, from Resources/Text/{language}.json.</summary>
    public static class Words
    {
        [Serializable] class Row { public string key, text; }
        [Serializable] class Table { public Row[] rows; }
        static Dictionary<string, string> map;

        public static string Get(string key)
        {
            if (map == null)
            {
                map = new Dictionary<string, string>();
                var code = Application.systemLanguage switch { SystemLanguage.French => "fr", _ => "en" };
                var asset = Resources.Load<TextAsset>($"Text/{code}");
                if (!asset) asset = Resources.Load<TextAsset>("Text/en");
                foreach (var r in JsonUtility.FromJson<Table>(asset.text).rows) map[r.key] = r.text;
            }
            // A city may have its own words for the same thing, under key@city.
            if (Game.City != City.Toronto && map.TryGetValue($"{key}@{Game.City.Id()}", out var own)) return own;
            return map.TryGetValue(key, out var t) ? t : key;
        }

        public static string Of(City city, string key) { Get(key); return map.TryGetValue($"{key}@{city.Id()}", out var own) ? own : Get(key); }

        public static string Get(string key, params object[] args) => string.Format(Get(key), args);
    }
}
