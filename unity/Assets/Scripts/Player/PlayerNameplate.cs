using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Name tag above other players. Uses <see cref="NetworkedPlayerController.EffectiveDisplayName"/> and the
    /// effective firm for both text and colour, so a stolen identity is indistinguishable from the real person.
    /// </summary>
    public class PlayerNameplate : MonoBehaviour
    {
        private const float StandingHeight = 2.12f;
        private const float SeatedHeight = 1.72f;

        private NetworkedPlayerController _player;
        private BonkIdentityController _bonk;
        private WorldNameTag _tag;

        private void Start()
        {
            _player = GetComponent<NetworkedPlayerController>();
            _bonk = GetComponent<BonkIdentityController>();
            _tag = WorldNameTag.Create(transform, StandingHeight, 1f, 18f);
        }

        private void LateUpdate()
        {
            if (_tag == null || _player == null)
            {
                return;
            }

            string shownName = string.IsNullOrWhiteSpace(_player.EffectiveDisplayName) ? "Employee" : _player.EffectiveDisplayName;
            bool waiting = MatchLoopManager.Instance != null && MatchLoopManager.Instance.currentPhase == MatchPhase.Lobby;
            _tag.Set(_player.isBot && waiting ? shownName + " (bot)" : shownName, ColorFor(shownName, _player.EffectiveFirm));
            _tag.SetHeight(_player.isSeatedAtDesk ? SeatedHeight : StandingHeight);
            _tag.SetHidden(_player.isLocalPlayer || (_bonk != null && _bonk.isKnockedOut));
        }

        /// <summary>JK Morgan names are greens and blues, Coldman Snacks names are reds and golds.</summary>
        private static Color ColorFor(string shownName, FirmId firm)
        {
            float t = CharacterVisual.StableHash(shownName) % 100 / 100f;
            return firm switch
            {
                FirmId.FirmA => Color.HSVToRGB(Mathf.Lerp(0.36f, 0.58f, t), 0.62f, 0.92f),
                FirmId.FirmB => Color.HSVToRGB(Mathf.Repeat(Mathf.Lerp(-0.04f, 0.13f, t), 1f), 0.66f, 0.98f),
                _ => new Color(0.88f, 0.88f, 0.84f)
            };
        }
    }
}
