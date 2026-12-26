using System;

namespace SixCity.Core
{
    /// <summary>The device's photo library. Save is null where there is none; pictures then go to the game's own folder.</summary>
    public static class Album
    {
        /// <summary>Takes a PNG and says later whether it was kept.</summary>
        public static Action<byte[], Action<bool>> Save;
    }
}
