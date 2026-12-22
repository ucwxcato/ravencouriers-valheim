using System;
using UnityEngine;

namespace RavenCouriers.Flight
{
    // Reuses Hugin's visual hierarchy and Animator when the game has created him.
    // The Raven behaviour component itself is never cloned, so the coop raven cannot
    // start tutorials, talk, teleport, or steal Hugin's singleton instance.
    internal static class RavenAppearance
    {
        private static Material _darkMaterial;
        private static Material _beakMaterial;
        private static bool _loggedSource;

        internal static bool HuginAvailable => global::Raven.m_instance != null && global::Raven.m_instance.m_visual != null;

        internal static GameObject CreatePerched()
        {
            GameObject root = CreateHuginVisual(false);
            if (root == null) root = CreateProcedural(false);
            root.name = "RC_PerchedRaven";
            return root;
        }

        internal static GameObject CreateFlying()
        {
            GameObject root = CreateHuginVisual(true);
            if (root == null) root = CreateProcedural(true);
            root.name = "RC_FlyingRaven";
            return root;
        }

        private static GameObject CreateHuginVisual(bool flying)
        {
            global::Raven hugin = global::Raven.m_instance;
            if (hugin == null || hugin.m_visual == null) return null;

            try
            {
                GameObject root = UnityEngine.Object.Instantiate(hugin.m_visual);
                root.name = flying ? "RC_HuginVisual_Flight" : "RC_HuginVisual_Perched";
                root.SetActive(false);

                foreach (global::Raven behaviour in root.GetComponentsInChildren<global::Raven>(true))
                {
                    UnityEngine.Object.Destroy(behaviour);
                }
                foreach (ZNetView view in root.GetComponentsInChildren<ZNetView>(true))
                {
                    UnityEngine.Object.Destroy(view);
                }
                foreach (ZSyncTransform sync in root.GetComponentsInChildren<ZSyncTransform>(true))
                {
                    UnityEngine.Object.Destroy(sync);
                }
                foreach (Collider collider in root.GetComponentsInChildren<Collider>(true))
                {
                    collider.enabled = false;
                }
                foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    renderer.enabled = true;
                }

                Animator animator = root.GetComponentInChildren<Animator>();
                if (animator != null)
                {
                    animator.applyRootMotion = false;
                }
                root.SetActive(true);
                if (animator != null)
                {
                    animator.SetTrigger(flying ? "flyaway" : "teleportin");
                }
                if (!_loggedSource)
                {
                    _loggedSource = true;
                    Plugin.Info("Raven visuals are using Hugin's model and Animator.");
                }
                return root;
            }
            catch (Exception ex)
            {
                Plugin.Error("Could not clone Hugin's visual: " + ex);
                return null;
            }
        }

        private static GameObject CreateProcedural(bool flying)
        {
            if (!_loggedSource)
            {
                _loggedSource = true;
                Plugin.Info("Hugin was not available; raven visuals are using the procedural fallback.");
            }
            var root = new GameObject(flying ? "RC_ProceduralRaven_Flight" : "RC_ProceduralRaven_Perched");
            var model = new GameObject("Model").transform;
            model.SetParent(root.transform, false);

            Material dark = DarkMaterial();
            Material beak = BeakMaterial();
            GameObject body = Part(PrimitiveType.Sphere, model, new Vector3(0f, flying ? 0f : 0.27f, 0f),
                flying ? new Vector3(0.28f, 0.24f, 0.52f) : new Vector3(0.30f, 0.40f, 0.34f), dark);
            body.name = "Body";

            Transform head = Part(PrimitiveType.Sphere, model,
                new Vector3(0f, flying ? 0.12f : 0.58f, flying ? 0.34f : 0.15f),
                new Vector3(0.22f, 0.23f, 0.24f), dark).transform;
            head.name = "Head";

            GameObject beakPart = Part(PrimitiveType.Cube, head,
                new Vector3(0f, -0.02f, 0.16f), new Vector3(0.09f, 0.06f, 0.20f), beak);
            beakPart.name = "Beak";

            GameObject tail = Part(PrimitiveType.Cube, model,
                new Vector3(0f, flying ? 0f : 0.18f, flying ? -0.38f : -0.26f),
                flying ? new Vector3(0.18f, 0.05f, 0.42f) : new Vector3(0.20f, 0.05f, 0.36f), dark);
            tail.transform.localRotation = Quaternion.Euler(flying ? 0f : -25f, 0f, 0f);

            Transform leftWing;
            Transform rightWing;
            if (flying)
            {
                leftWing = Wing(model, dark, -1f);
                rightWing = Wing(model, dark, 1f);
            }
            else
            {
                leftWing = FoldedWing(model, dark, -1f);
                rightWing = FoldedWing(model, dark, 1f);
            }

            var modelInfo = root.AddComponent<RavenModelInfo>();
            modelInfo.Head = head;
            modelInfo.LeftWing = leftWing;
            modelInfo.RightWing = rightWing;
            modelInfo.Procedural = true;
            modelInfo.Flying = flying;
            return root;
        }

        private static Transform Wing(Transform parent, Material material, float side)
        {
            var pivot = new GameObject(side < 0 ? "LeftWing" : "RightWing").transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = new Vector3(side * 0.16f, 0.04f, 0f);
            GameObject wing = Part(PrimitiveType.Cube, pivot, new Vector3(side * 0.34f, 0f, -0.05f),
                new Vector3(0.72f, 0.055f, 0.34f), material);
            wing.transform.localRotation = Quaternion.Euler(0f, side * 12f, side * -8f);
            return pivot;
        }

        private static Transform FoldedWing(Transform parent, Material material, float side)
        {
            var pivot = new GameObject(side < 0 ? "LeftWing" : "RightWing").transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = new Vector3(side * 0.17f, 0.28f, -0.03f);
            GameObject wing = Part(PrimitiveType.Cube, pivot, Vector3.zero,
                new Vector3(0.09f, 0.30f, 0.42f), material);
            wing.transform.localRotation = Quaternion.Euler(10f, 0f, side * -12f);
            return pivot;
        }

        private static GameObject Part(PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            Collider collider = part.GetComponent<Collider>();
            if (collider != null) UnityEngine.Object.Destroy(collider);
            Renderer renderer = part.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = material;
            return part;
        }

        private static Material DarkMaterial()
        {
            if (_darkMaterial != null) return _darkMaterial;
            Shader shader = Shader.Find("Custom/Piece") ?? Shader.Find("Standard");
            _darkMaterial = new Material(shader) { name = "RC_RavenFeathers", color = new Color(0.035f, 0.04f, 0.05f, 1f) };
            if (_darkMaterial.HasProperty("_Glossiness")) _darkMaterial.SetFloat("_Glossiness", 0.15f);
            return _darkMaterial;
        }

        private static Material BeakMaterial()
        {
            if (_beakMaterial != null) return _beakMaterial;
            Shader shader = Shader.Find("Custom/Piece") ?? Shader.Find("Standard");
            _beakMaterial = new Material(shader) { name = "RC_RavenBeak", color = new Color(0.12f, 0.10f, 0.08f, 1f) };
            return _beakMaterial;
        }
    }

    internal sealed class RavenModelInfo : MonoBehaviour
    {
        internal Transform Head;
        internal Transform LeftWing;
        internal Transform RightWing;
        internal bool Procedural;
        internal bool Flying;
    }

    internal sealed class RavenVisual : MonoBehaviour
    {
        private string _flightId;
        private Vector3 _source;
        private Vector3 _destination;
        private double _departedAt;
        private double _outboundDuration;
        private double _returnDuration;
        private long _directRecipient;
        private RavenModelInfo _model;
        private float _phase;
        private bool _returnSoundPlayed;

        internal static void Spawn(string flightId, Vector3 source, Vector3 destination,
            double departedAt, double outboundDuration, double returnDuration, long directRecipient)
        {
            var root = new GameObject("RC_RavenFlight_" + flightId);
            var visual = root.AddComponent<RavenVisual>();
            visual._flightId = flightId;
            visual._source = source;
            visual._destination = destination;
            visual._departedAt = departedAt;
            visual._outboundDuration = outboundDuration;
            visual._returnDuration = returnDuration;
            visual._directRecipient = directRecipient;
            root.transform.position = source;
            visual.Build();
            if (ZNet.instance == null || ZNet.instance.GetTimeSeconds() - departedAt < 2d)
            {
                RavenAudio.PlayLaunch(source);
            }
        }

        private void Build()
        {
            GameObject model = RavenAppearance.CreateFlying();
            model.transform.SetParent(transform, false);
            _model = model.GetComponent<RavenModelInfo>();
        }

        private void Update()
        {
            if (ZNet.instance == null || _outboundDuration <= 0d || _returnDuration <= 0d)
            {
                Destroy(gameObject);
                return;
            }

            double now = ZNet.instance.GetTimeSeconds();
            double returnAt = _departedAt + _outboundDuration + _returnDuration;
            if (!_returnSoundPlayed && now >= returnAt)
            {
                _returnSoundPlayed = true;
                RavenAudio.PlayReturn(_source);
            }
            if (now > returnAt + 2d)
            {
                Destroy(gameObject);
                return;
            }

            Vector3 destination = CurrentDestination();
            var from = new Vec3(_source.x, _source.y, _source.z);
            var to = new Vec3(destination.x, destination.y, destination.z);
            Vec3 position = FlightRules.PositionAt(from, to, now, _departedAt, _outboundDuration, _returnDuration);
            double outboundT = Math.Min(1d, Math.Max(0d, (now - _departedAt) / _outboundDuration));
            double returnT = Math.Min(1d, Math.Max(0d, (now - _departedAt - _outboundDuration) / _returnDuration));
            double arc = now < _departedAt + _outboundDuration
                ? Math.Sin(outboundT * Math.PI)
                : Math.Sin(returnT * Math.PI);

            Vector3 next = new Vector3((float)position.X, (float)position.Y + (float)(arc * 5d), (float)position.Z);
            Vector3 previous = transform.position;
            transform.position = next;

            Vector3 direction = next - previous;
            if (direction.sqrMagnitude > 0.0001f)
            {
                Quaternion facing = Quaternion.LookRotation(direction.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, facing, Time.deltaTime * 8f);
            }

            if (_model != null && _model.Procedural)
            {
                _phase += Time.deltaTime * 12f;
                float flap = Mathf.Sin(_phase) * 32f;
                if (_model.LeftWing != null) _model.LeftWing.localRotation = Quaternion.Euler(0f, 0f, 20f + flap);
                if (_model.RightWing != null) _model.RightWing.localRotation = Quaternion.Euler(0f, 0f, -20f - flap);
                if (_model.Head != null) _model.Head.localRotation = Quaternion.Euler(Mathf.Sin(_phase * 0.25f) * 4f, 0f, 0f);
            }
        }

        private Vector3 CurrentDestination()
        {
            if (_directRecipient != 0L)
            {
                Player player = Player.GetPlayer(_directRecipient);
                if (player != null) return player.transform.position + Vector3.up * 1.5f;
            }
            return _destination;
        }
    }
}
