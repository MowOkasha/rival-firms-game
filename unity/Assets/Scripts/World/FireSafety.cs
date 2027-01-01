using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// What a fire does on everybody's own computer: an alarm that rings until it is out, a red light turning on the
    /// ceiling, a warning for the people who work there, and water when the sprinklers come on.
    /// </summary>
    public class FireSafety : MonoBehaviour
    {
        private sealed class Area
        {
            public FirmId Firm;
            public AudioSource Bell;
            public Light Lamp;
            public ParticleSystem Rain;
            public AudioSource Water;
            public float Since;
            public bool Burning;
        }

        private static readonly Vector2 RainArea = new Vector2(16f, 16f);
        private Area[] _areas;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            GameObject host = new GameObject("FireSafety");
            DontDestroyOnLoad(host);
            host.AddComponent<FireSafety>();
        }

        private void Awake()
        {
            _areas = new[] { new Area { Firm = FirmId.FirmA }, new Area { Firm = FirmId.FirmB }, new Area { Firm = FirmId.None } };
        }

        private void Update()
        {
            FirmSystemsManager systems = FirmSystemsManager.Instance;
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            foreach (Area area in _areas)
            {
                IBurnable fire = systems != null && local != null ? Burnables.FireIn(area.Firm) : null;
                float wet = systems != null && local != null ? systems.SprinklersLeft(area.Firm) : 0f;
                if (fire != null && !area.Burning)
                {
                    area.Since = Time.time;
                }

                area.Burning = fire != null;
                Ring(area, fire, wet);
                Pour(area, wet, local);
            }
        }

        private void Ring(Area area, IBurnable fire, float wet)
        {
            bool ringing = fire != null || wet > 0f;
            if (ringing && area.Bell == null)
            {
                GameObject alarm = new GameObject("FireAlarm");
                alarm.transform.SetParent(transform, false);
                area.Bell = alarm.AddComponent<AudioSource>();
                area.Bell.clip = GameplaySfxManager.Instance != null ? GameplaySfxManager.Instance.FireAlarmClip : null;
                area.Bell.loop = true;
                area.Bell.spatialBlend = 1f;
                area.Bell.rolloffMode = AudioRolloffMode.Linear;
                area.Bell.minDistance = 5f;
                area.Bell.maxDistance = 34f;
                area.Bell.volume = 0.5f;
                area.Lamp = alarm.AddComponent<Light>();
                area.Lamp.type = LightType.Point;
                area.Lamp.color = new Color(1f, 0.10f, 0.06f);
                area.Lamp.range = 11f;
            }

            if (area.Bell == null)
            {
                return;
            }

            if (fire != null)
            {
                Vector3 at = fire.FirePoint;
                area.Bell.transform.position = new Vector3(at.x, 2.9f, at.z);
            }

            area.Lamp.enabled = ringing;
            area.Lamp.intensity = 1.5f + 2.5f * Mathf.Max(0f, Mathf.Sin(Time.time * 5f));
            if (ringing != area.Bell.isPlaying)
            {
                if (ringing)
                {
                    area.Bell.Play();
                }
                else
                {
                    area.Bell.Stop();
                }
            }
        }

        /// <summary>It only needs to rain where somebody is looking, so the shower follows you round the wet rooms.</summary>
        private static void Pour(Area area, float wet, NetworkedPlayerController local)
        {
            if (wet > 0f && area.Rain == null)
            {
                area.Rain = Effects.Rain(RainArea);
                area.Water = Effects.Hiss(area.Rain.transform);
                area.Water.pitch = 0.6f;
            }

            if (area.Rain == null)
            {
                return;
            }

            Camera eye = local != null ? local.ViewCamera : null;
            Vector3 you = eye != null ? eye.transform.position + Vector3.ProjectOnPlane(eye.transform.forward, Vector3.up).normalized * 4f : Vector3.zero;
            float x = area.Firm == FirmId.None ? Mathf.Clamp(you.x, 0f, 0f) : Mathf.Clamp(Mathf.Abs(you.x), 7f + RainArea.x * 0.5f, 41f - RainArea.x * 0.5f) * (area.Firm == FirmId.FirmA ? -1f : 1f);
            float half = area.Firm == FirmId.None ? 7f : 10f;
            ParticleSystem.ShapeModule shape = area.Rain.shape;
            shape.scale = new Vector3(area.Firm == FirmId.None ? 13.6f : RainArea.x, RainArea.y, 0.05f);
            area.Rain.transform.position = new Vector3(x, 3.7f, Mathf.Clamp(you.z, -10f + RainArea.y * 0.5f, 10f - RainArea.y * 0.5f));
            ParticleSystem.EmissionModule emission = area.Rain.emission;
            bool close = Mathf.Abs(you.x - x) < RainArea.x * 0.5f + half + 4f;
            emission.enabled = wet > 0.4f && close;
            area.Water.volume = Mathf.MoveTowards(area.Water.volume, wet > 0f && close ? 0.6f : 0f, Time.deltaTime * 2f);
        }

        private void OnGUI()
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (local == null || Event.current.type != EventType.Repaint || FirmSystemsManager.Instance == null || VictoryStage.IsShowing || RoleIntro.IsShowing || NetworkedPlayerController.FilmCamera != null)
            {
                return;
            }

            foreach (Area area in _areas)
            {
                if (area.Firm != local.firmId)
                {
                    continue;
                }

                float wet = FirmSystemsManager.Instance.SprinklersLeft(area.Firm);
                if (!area.Burning && wet <= 0f)
                {
                    continue;
                }

                MenuGui.Begin();
                int left = Mathf.Max(0, Mathf.CeilToInt(FirmSystemsManager.FireSpreadSeconds - (Time.time - area.Since)));
                string text = wet > 0f ? "SPRINKLERS! Mind the floor." : $"FIRE IN YOUR OFFICE! Sprinklers in {left}";
                float w = MenuGui.TextWidth(text, 30, MenuGui.Face.Display) + 56f;
                Rect bar = new Rect((MenuGui.Width - w) * 0.5f, 280f, w, 52f);
                MenuGui.Fill(bar, wet > 0f ? MenuGui.Hex(0x1F5FA8, 0.94f) : Color.Lerp(MenuGui.Hex(0xA5161C), MenuGui.Hex(0xE2452B), 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f)), 8f);
                MenuGui.Text(bar, text, 30, Color.white, MenuGui.Face.Display, TextAnchor.MiddleCenter);
            }
        }
    }
}
