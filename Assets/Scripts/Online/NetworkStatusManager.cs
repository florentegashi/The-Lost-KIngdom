using System;
using UnityEngine;

namespace LostKingdom.Online
{
    /// <summary>
    /// Whether the online services can be reached. Combines the device's own connection state with the outcome of real
    /// requests, because a connected network does not guarantee that Firebase is reachable.
    /// </summary>
    public static class NetworkStatusManager
    {
        static bool lastRequestReached = true;
        static bool wasOnline = true;

        public static event Action<bool> Changed;
        public static bool HasNetwork => Application.internetReachability != NetworkReachability.NotReachable;
        public static bool Online => HasNetwork && lastRequestReached;

        internal static void Report(bool reached) { lastRequestReached = reached; Poll(); }

        /// <summary>Called regularly by OnlineServices to notice cables and Wi-Fi coming and going.</summary>
        internal static void Poll()
        {
            bool now = Online;
            if (now == wasOnline) return;
            wasOnline = now;
            Changed?.Invoke(now);
        }
    }
}
