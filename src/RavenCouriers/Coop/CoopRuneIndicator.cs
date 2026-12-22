using UnityEngine;

namespace RavenCouriers.Coop
{
    // Subtle glowing runestone sigil and warm point light above the coop entrance when mail is waiting.
    internal sealed class CoopRuneIndicator : MonoBehaviour
    {
        private static Material _runeMaterial;

        private GameObject _visualRoot;
        private Light _light;
        private Material _instanceMaterial;
        private bool _active;
        private float _phase;

        internal void SetActive(bool active)
        {
            if (_active == active && _visualRoot != null) return;
            _active = active;

            if (active && _visualRoot == null)
            {
                Build();
            }

            if (_visualRoot != null)
            {
                _visualRoot.SetActive(active);
            }
        }

        private void Update()
        {
            if (!_active || _visualRoot == null) return;

            _phase += Time.deltaTime * 2.4f;
            float pulse = 0.5f + 0.5f * Mathf.Sin(_phase);

            if (_light != null)
            {
                _light.intensity = Mathf.Lerp(1.1f, 1.85f, pulse);
            }

            if (_instanceMaterial != null)
            {
                float alpha = Mathf.Lerp(0.74f, 1.0f, pulse);
                _instanceMaterial.color = new Color(1f, 0.84f, 0.44f, alpha);
            }
        }

        private void OnDestroy()
        {
            if (_instanceMaterial != null)
            {
                Destroy(_instanceMaterial);
                _instanceMaterial = null;
            }
        }

        private void Build()
        {
            _visualRoot = new GameObject("RC_UnreadRune");
            _visualRoot.transform.SetParent(transform, false);
            _visualRoot.transform.localPosition = new Vector3(0f, 1.88f, 0.56f);
            _visualRoot.transform.localRotation = Quaternion.identity;

            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "RuneQuad";
            quad.transform.SetParent(_visualRoot.transform, false);
            quad.transform.localScale = new Vector3(0.30f, 0.30f, 0.30f);
            // Face outward (+Z) from the front of the coop; add a slight tilt so it reads cleanly.
            quad.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            Collider collider = quad.GetComponent<Collider>();
            if (collider != null) Destroy(collider);

            Renderer renderer = quad.GetComponent<Renderer>();
            if (renderer != null)
            {
                _instanceMaterial = new Material(SharedRuneMaterial());
                renderer.sharedMaterial = _instanceMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            _light = _visualRoot.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = new Color(1f, 0.78f, 0.34f);
            _light.range = 4.5f;
            _light.intensity = 1.4f;
            _light.shadows = LightShadows.None;
        }

        private static Material SharedRuneMaterial()
        {
            if (_runeMaterial != null) return _runeMaterial;

            const int size = 64;
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - 31.5f) / 28f;
                    float ny = (y - 31.5f) / 28f;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);

                    // Soft radial halo.
                    float halo = Mathf.Clamp01(1f - dist * 1.05f);
                    halo = halo * halo * 0.48f;

                    // Crisp diamond ring + Nordic mail-rune core.
                    float diamond = Mathf.Abs(nx) * 0.85f + Mathf.Abs(ny) * 0.72f;
                    bool ring = diamond >= 0.62f && diamond <= 0.74f;
                    bool stem = Mathf.Abs(nx + 0.08f) <= 0.065f && Mathf.Abs(ny) <= 0.48f;
                    bool upperArm = nx >= -0.08f && nx <= 0.30f && Mathf.Abs(ny - (0.34f - (nx + 0.08f) * 0.65f)) <= 0.06f;
                    bool lowerArm = nx >= -0.08f && nx <= 0.30f && Mathf.Abs(ny - (0.04f - (nx + 0.08f) * 0.65f)) <= 0.06f;

                    float sigil = (ring || stem || upperArm || lowerArm) ? 1.0f : 0f;
                    float alpha = Mathf.Clamp01(Mathf.Max(halo, sigil));
                    pixels[y * size + x] = new Color32(255, 224, 132, (byte)(alpha * 255f));
                }
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RC_UnreadRuneTexture",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);

            Shader shader = Shader.Find("Sprites/Default")
                ?? Shader.Find("Particles/Standard Unlit")
                ?? Shader.Find("Unlit/Transparent");
            _runeMaterial = new Material(shader)
            {
                name = "RC_UnreadRuneMaterial",
                mainTexture = texture,
                color = new Color(1f, 0.84f, 0.44f, 0.92f)
            };
            return _runeMaterial;
        }
    }
}
