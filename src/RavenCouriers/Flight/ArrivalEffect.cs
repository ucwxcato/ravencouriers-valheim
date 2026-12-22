using UnityEngine;

namespace RavenCouriers.Flight
{
    // A short, asset-free arrival burst: warm light, a ring on the ground, and rising motes.
    internal static class ArrivalEffect
    {
        private static Material _particleMaterial;

        internal static void Spawn(Vector3 position)
        {
            if (position == Vector3.zero) return;
            RavenAudio.PlayArrival(position);
            var root = new GameObject("RC_ArrivalEffect");
            root.transform.position = position;

            Light light = root.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.74f, 0.36f);
            light.range = 8f;
            light.intensity = 3.2f;

            ParticleSystem particles = root.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = particles.main;
            main.duration = 1.1f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.16f);
            main.startColor = new Color(1f, 0.82f, 0.46f, 0.95f);
            main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emission = particles.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 36) });

            ParticleSystem.ShapeModule shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.45f;

            ParticleSystemRenderer renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = ParticleMaterial();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            particles.Play();

            GameObject ring = CreateRing(position);
            var pulse = root.AddComponent<ArrivalPulse>();
            pulse.Light = light;
            pulse.Ring = ring.GetComponent<LineRenderer>();
        }

        private static GameObject CreateRing(Vector3 position)
        {
            var ring = new GameObject("ArrivalRing");
            ring.transform.position = position + Vector3.down * 0.9f;
            LineRenderer line = ring.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.loop = true;
            line.positionCount = 48;
            line.startWidth = 0.055f;
            line.endWidth = 0.025f;
            line.numCapVertices = 2;
            line.material = ParticleMaterial();
            line.startColor = new Color(1f, 0.80f, 0.40f, 0.9f);
            line.endColor = new Color(1f, 0.56f, 0.18f, 0.55f);
            for (int i = 0; i < line.positionCount; i++)
            {
                float angle = i / (float)line.positionCount * Mathf.PI * 2f;
                line.SetPosition(i, new Vector3(Mathf.Cos(angle) * 0.4f, 0f, Mathf.Sin(angle) * 0.4f));
            }
            return ring;
        }

        private static Material ParticleMaterial()
        {
            if (_particleMaterial != null) return _particleMaterial;

            const int size = 32;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - (size - 1) * 0.5f) / (size * 0.5f);
                    float dy = (y - (size - 1) * 0.5f) / (size * 0.5f);
                    float alpha = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * alpha * 255f));
                }
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);

            Shader shader = Shader.Find("Particles/Standard Unlit")
                ?? Shader.Find("Legacy Shaders/Particles/Alpha Blended")
                ?? Shader.Find("Sprites/Default");
            _particleMaterial = new Material(shader) { name = "RC_ArrivalMotes", mainTexture = texture };
            _particleMaterial.SetColor("_Color", Color.white);
            return _particleMaterial;
        }
    }

    internal sealed class ArrivalPulse : MonoBehaviour
    {
        internal Light Light;
        internal LineRenderer Ring;
        private float _age;
        private Material _ringMaterial;

        private void Awake()
        {
            if (Ring != null) _ringMaterial = Ring.material;
        }

        private void Update()
        {
            _age += Time.deltaTime;
            float t = Mathf.Clamp01(_age / 1.5f);
            if (Light != null) Light.intensity = Mathf.Lerp(3.2f, 0f, t);
            if (Ring != null)
            {
                float radius = Mathf.Lerp(0.4f, 2.7f, t);
                for (int i = 0; i < Ring.positionCount; i++)
                {
                    float angle = i / (float)Ring.positionCount * Mathf.PI * 2f;
                    Ring.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius));
                }
                Color color = Ring.startColor;
                color.a = Mathf.Lerp(0.9f, 0f, t);
                Ring.startColor = color;
                Ring.endColor = new Color(color.r, color.g, color.b, 0f);
            }
            if (_age >= 1.7f) Destroy(gameObject);
        }
    }
}
