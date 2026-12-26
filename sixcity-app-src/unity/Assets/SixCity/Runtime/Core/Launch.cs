using System;

namespace SixCity.Core
{
    /// <summary>Options given at launch, for checks and measurements. Apple TV and iPhone pass none to Unity, so there they come in the environment variable SIXCITY.</summary>
    public static class Launch
    {
        static string[] all;
        public static string[] Options
        {
            get
            {
                if (all != null) return all;
                var extra = Environment.GetEnvironmentVariable("SIXCITY");
                var given = Environment.GetCommandLineArgs();
                if (string.IsNullOrEmpty(extra)) return all = given;
                var more = extra.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                all = new string[given.Length + more.Length];
                given.CopyTo(all, 0); more.CopyTo(all, given.Length);
                return all;
            }
        }
    }
}
