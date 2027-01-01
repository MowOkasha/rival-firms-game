using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// The offices are lit mostly by soft ambient light, which a breaker cannot switch off.
    /// This dims it for a player standing in an office whose power is cut.
    /// </summary>
    public class OfficePowerMood : MonoBehaviour
    {
        private const float BlackoutLevel = 0.16f;

        private Color _sky;
        private Color _equator;
        private Color _ground;
        private float _level = 1f;

        private void Awake()
        {
            _sky = RenderSettings.ambientSkyColor;
            _equator = RenderSettings.ambientEquatorColor;
            _ground = RenderSettings.ambientGroundColor;
        }

        private void OnDestroy()
        {
            Apply(1f);
        }

        private void Update()
        {
            float target = 1f;
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (local != null && FirmSystemsManager.Instance != null)
            {
                Vector3 position = NetworkedPlayerController.FilmCamera != null ? NetworkedPlayerController.FilmCamera.transform.position : local.transform.position;
                if ((FirmSystemsManager.Instance.IsPowerCut(FirmId.FirmA) && OfficeZones.IsInsideOffice(FirmId.FirmA, position))
                    || (FirmSystemsManager.Instance.IsPowerCut(FirmId.FirmB) && OfficeZones.IsInsideOffice(FirmId.FirmB, position)))
                {
                    target = BlackoutLevel;
                }
            }

            if (!Mathf.Approximately(_level, target))
            {
                _level = Mathf.MoveTowards(_level, target, Time.deltaTime * 4f);
                Apply(_level);
            }
        }

        private void Apply(float level)
        {
            RenderSettings.ambientSkyColor = _sky * level;
            RenderSettings.ambientEquatorColor = _equator * level;
            RenderSettings.ambientGroundColor = _ground * level;
        }
    }
}
