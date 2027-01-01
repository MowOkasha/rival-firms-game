using UnityEngine;

namespace RivalFirms
{
    /// <summary>Smoke, spray and sprinkler water. The two materials are made by StylePassBuilder so builds include them.</summary>
    public static class Effects
    {
        private static AudioClip _hiss;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _hiss = null;

        private static ParticleSystem Make(Transform parent, string name, string material, int most)
        {
            GameObject host = new GameObject(name);
            host.transform.SetParent(parent, false);
            ParticleSystem system = host.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = most;
            main.loop = true;
            main.playOnAwake = true;
            ParticleSystemRenderer renderer = host.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = Resources.Load<Material>("FX/" + material);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return system;
        }

        private static void Fade(ParticleSystem system, float strongest)
        {
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            Gradient fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(strongest, 0.10f), new GradientAlphaKey(strongest * 0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            color.color = fade;
        }

        private static void Grow(ParticleSystem system, float from, float to)
        {
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, from), new Keyframe(0.35f, to * 0.8f), new Keyframe(1f, to)));
        }

        /// <summary>A thin dark column over a fire, so you see it from across the room.</summary>
        public static ParticleSystem FireSmoke(Transform parent, float size)
        {
            ParticleSystem system = Make(parent, "FireSmoke", "Smoke", 70);
            system.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            ParticleSystem.MainModule main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 2.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f * size, 0.75f * size);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.13f, 0.12f, 0.12f), new Color(0.30f, 0.29f, 0.28f));
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 16f;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 9f;
            shape.radius = 0.10f * size;
            Fade(system, 0.55f);
            Grow(system, 0.45f, 1.7f);
            system.Play();
            return system;
        }

        /// <summary>White foam that hangs around long enough to hide behind.</summary>
        public static ParticleSystem Spray(Transform parent)
        {
            ParticleSystem system = Make(parent, "ExtinguisherSpray", "Smoke", 420);
            ParticleSystem.MainModule main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(SmokeScreen.Seconds * 0.8f, SmokeScreen.Seconds * 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(6f, 9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.3f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.94f, 0.95f, 0.97f), new Color(0.80f, 0.83f, 0.87f));
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 62f;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 9f;
            shape.radius = 0.02f;
            ParticleSystem.LimitVelocityOverLifetimeModule brake = system.limitVelocityOverLifetime;
            brake.enabled = true;
            brake.limit = 0.25f;
            brake.dampen = 0.13f;
            ParticleSystem.CollisionModule bounce = system.collision;
            bounce.enabled = true;
            bounce.type = ParticleSystemCollisionType.World;
            bounce.quality = ParticleSystemCollisionQuality.Medium;
            bounce.bounce = 0.1f;
            bounce.dampen = 0.6f;
            bounce.radiusScale = 0.15f;
            Fade(system, 0.80f);
            Grow(system, 0.12f, 1.25f);
            system.Play();
            return system;
        }

        /// <summary>Indoor rain over a box of the given size.</summary>
        public static ParticleSystem Rain(Vector2 area)
        {
            ParticleSystem system = Make(null, "Sprinklers", "Water", 2600);
            system.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            ParticleSystem.MainModule main = system.main;
            main.startLifetime = 0.55f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(6f, 7.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.011f);
            main.startColor = new Color(0.80f, 0.91f, 1f, 0.55f);
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 4200f;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(area.x, area.y, 0.05f);
            ParticleSystemRenderer renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.022f;
            renderer.lengthScale = 2f;
            system.Play();
            return system;
        }

        public static AudioSource Hiss(Transform parent)
        {
            if (_hiss == null)
            {
                const int rate = 22050;
                float[] data = new float[rate];
                System.Random random = new System.Random(7);
                float low = 0f;
                for (int i = 0; i < data.Length; i++)
                {
                    float noise = (float)random.NextDouble() * 2f - 1f;
                    low = Mathf.Lerp(low, noise, 0.35f);
                    data[i] = (noise - low) * 0.5f;
                }

                _hiss = AudioClip.Create("Hiss", data.Length, 1, rate, false);
                _hiss.SetData(data, 0);
            }

            AudioSource source = parent.gameObject.AddComponent<AudioSource>();
            source.clip = _hiss;
            source.loop = true;
            source.spatialBlend = 1f;
            source.minDistance = 1.5f;
            source.maxDistance = 16f;
            source.volume = 0f;
            source.Play();
            return source;
        }
    }
}
