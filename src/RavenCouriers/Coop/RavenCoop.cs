using UnityEngine;

namespace RavenCouriers.Coop
{
    // Runtime component on every RC_Coop. Holds coop metadata in ZDO, so it persists with the world.
    // Items live in the native Container (the inbox for the MVP). Outbox, flight, and nest handling come next.
    internal sealed class RavenCoop : MonoBehaviour
    {
        internal const string NameKey = "rc_name";

        private void Start()
        {
            ZNetView view = GetComponent<ZNetView>();
            if (view == null || !view.IsValid()) return;

            // Name prompt comes later in Phase 1. Until then, give every coop a stable placeholder name once.
            if (view.IsOwner() && string.IsNullOrEmpty(view.GetZDO().GetString(NameKey, "")))
            {
                view.GetZDO().Set(NameKey, "Coop " + Random.Range(1000, 9999));
            }
        }

        internal string CoopName
        {
            get
            {
                ZNetView view = GetComponent<ZNetView>();
                return view != null && view.IsValid() ? view.GetZDO().GetString(NameKey, "") : "";
            }
        }
    }
}
