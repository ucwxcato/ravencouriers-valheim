using HarmonyLib;

namespace RavenCouriers.Coop
{
    // Players open a coop with the custom panel, never the native Container window.
    [HarmonyPatch(typeof(Container), nameof(Container.Interact))]
    internal static class CoopInteractPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Container __instance)
        {
            RavenCoop coop = __instance.GetComponent<RavenCoop>();
            if (coop == null) return true;

            CoopPanel.Open(coop);
            return false;
        }
    }

    [HarmonyPatch(typeof(Container), nameof(Container.GetHoverName))]
    internal static class CoopHoverNamePatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Container __instance, ref string __result)
        {
            RavenCoop coop = __instance.GetComponent<RavenCoop>();
            if (coop == null) return true;

            int unread = coop.UnreadCount;
            __result = unread > 0 ? $"Raven Coop (Unread: {unread})" : "Raven Coop";
            return false;
        }
    }
}
