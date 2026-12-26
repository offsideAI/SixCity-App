using System.IO;
using SixCity.Core;

namespace SixCity.Editor
{
    /// <summary>The city a command works on, from -city. Toronto came first and keeps its folders; every other city has its own inside them.</summary>
    public static class Town
    {
        public static City City { get; private set; } = Capture.Arg("-city", "toronto") == City.SanFrancisco.Id() ? City.SanFrancisco : City.Toronto;
        public static bool Home => City == City.Toronto;
        static string Sub => Home ? "" : "/" + City.Id();
        public static string Generated => "Assets/Generated" + Sub;
        public static string Build => "../data/build" + Sub;
        public static string Data => "../data" + Sub;
        public static void Go(City c) => City = c;
        /// <summary>True once this city's scene has been built.</summary>
        public static bool Built(City c) => File.Exists((c == City.Toronto ? "Assets/Generated" : "Assets/Generated/" + c.Id()) + "/City.unity");
    }
}
