namespace SixCity.Core
{
    public enum City { Toronto, SanFrancisco }

    /// <summary>What the game needs to know about a city before it is opened. Everything else is in the city's own scene.</summary>
    public static class Cities
    {
        public static string Id(this City c) => c == City.Toronto ? "toronto" : "sanfrancisco";
        /// <summary>Toronto came first and has no prefix; every other city's content is addressed inside its own name.</summary>
        public static string Prefix(this City c) => c == City.Toronto ? "" : c.Id() + "/";
        public static string Scene(this City c) => c.Prefix() + "City";
        /// <summary>The pack a city must be downloaded with, or null when it comes with the app.</summary>
        public static CityPack Pack(this City c) => c == City.Toronto ? null : CityPack.Of(c.Id());
        public static bool Ready(this City c) => c.Pack() is not { } p || p.Installed;
    }
}
