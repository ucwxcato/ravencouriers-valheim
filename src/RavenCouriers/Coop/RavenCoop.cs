using RavenCouriers.Flight;
using UnityEngine;

namespace RavenCouriers.Coop
{
    // Runtime component on every RC_Coop. Holds coop metadata in ZDO, so it persists with the world.
    // Each coop has exactly one raven, represented by the perched visual on the roof.
    internal sealed class RavenCoop : MonoBehaviour
    {
        internal const string NameKey = "rc_name";
        internal const string RavenAwayKey = "rc_raven_away";
        internal const string UnreadCountKey = "rc_unread_count";
        private const float PerchHeight = 2.30f;

        private GameObject _perchedRaven;
        private CoopRuneIndicator _runeIndicator;
        private float _fallbackVisualAt;

        private void Start()
        {
            _fallbackVisualAt = Time.time + 8f;
            ZNetView view = GetComponent<ZNetView>();
            if (view == null || !view.IsValid()) return;

            // Name prompt comes later. Until then, give every coop a stable placeholder name once.
            if (view.IsOwner() && string.IsNullOrEmpty(view.GetZDO().GetString(NameKey, "")))
            {
                view.GetZDO().Set(NameKey, "Coop " + Random.Range(1000, 9999));
            }
        }

        private void Update()
        {
            ZNetView view = GetComponent<ZNetView>();
            if (view == null || !view.IsValid()) return;

            UpdateUnreadRune(view);

            bool away = view.GetZDO().GetBool(RavenAwayKey, false);
            if (away)
            {
                if (_perchedRaven != null && _perchedRaven.activeSelf) _perchedRaven.SetActive(false);
                return;
            }

            if (_perchedRaven == null)
            {
                // Prefer Hugin's real model. The fallback keeps the coop usable if he is not
                // instantiated (for example on a dedicated server).
                if (!RavenAppearance.HuginAvailable && Time.time < _fallbackVisualAt) return;
                CreatePerchedRaven();
            }
            else if (!_perchedRaven.activeSelf)
            {
                _perchedRaven.SetActive(true);
                Animator animator = _perchedRaven.GetComponentInChildren<Animator>();
                if (animator != null)
                {
                    animator.Rebind();
                    animator.SetTrigger("teleportin");
                }
            }
            else
            {
                RavenModelInfo info = _perchedRaven.GetComponent<RavenModelInfo>();
                if (info != null && info.Procedural && RavenAppearance.HuginAvailable)
                {
                    Destroy(_perchedRaven);
                    _perchedRaven = null;
                }
            }
        }

        internal int UnreadCount
        {
            get
            {
                ZNetView view = GetComponent<ZNetView>();
                return view != null && view.IsValid() ? view.GetZDO().GetInt(UnreadCountKey, 0) : 0;
            }
        }

        private void UpdateUnreadRune(ZNetView view)
        {
            if (ZNet.instance != null && ZNet.instance.IsDedicated()) return;

            bool show = (Plugin.EnableUnreadRune == null || Plugin.EnableUnreadRune.Value)
                && view.GetZDO().GetInt(UnreadCountKey, 0) > 0;
            if (show && _runeIndicator == null)
            {
                _runeIndicator = gameObject.GetComponent<CoopRuneIndicator>() ?? gameObject.AddComponent<CoopRuneIndicator>();
            }
            if (_runeIndicator != null)
            {
                _runeIndicator.SetActive(show);
            }
        }

        internal bool IsRavenHome
        {
            get
            {
                ZNetView view = GetComponent<ZNetView>();
                return view != null && view.IsValid() && !view.GetZDO().GetBool(RavenAwayKey, false);
            }
        }

        internal bool IsOwner(long playerId)
        {
            ZNetView view = GetComponent<ZNetView>();
            return view != null && view.IsValid() && playerId != 0L
                && view.GetZDO().GetLong(ZDOVars.s_creator, 0L) == playerId;
        }

        internal string CoopName
        {
            get
            {
                ZNetView view = GetComponent<ZNetView>();
                return view != null && view.IsValid() ? view.GetZDO().GetString(NameKey, "") : "";
            }
        }

        private void CreatePerchedRaven()
        {
            _perchedRaven = RavenAppearance.CreatePerched();
            _perchedRaven.transform.SetParent(transform, false);
            _perchedRaven.transform.localPosition = new Vector3(0f, PerchHeight, 0f);
            _perchedRaven.transform.localRotation = Quaternion.identity;
            _perchedRaven.AddComponent<PerchedRavenIdle>();
        }
    }

    internal sealed class PerchedRavenIdle : MonoBehaviour
    {
        private RavenModelInfo _model;
        private Vector3 _startPosition;
        private float _phase;

        private void Awake()
        {
            _model = GetComponent<RavenModelInfo>();
            _startPosition = transform.localPosition;
            _phase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
        }

        private void Update()
        {
            _phase += Time.deltaTime;
            if (_model == null || !_model.Procedural) return;

            transform.localPosition = _startPosition + new Vector3(0f, Mathf.Sin(_phase * 1.3f) * 0.008f, 0f);
            if (_model.Head != null)
            {
                _model.Head.localRotation = Quaternion.Euler(Mathf.Sin(_phase * 0.8f) * 5f, Mathf.Sin(_phase * 0.37f) * 9f, 0f);
            }
        }
    }
}
