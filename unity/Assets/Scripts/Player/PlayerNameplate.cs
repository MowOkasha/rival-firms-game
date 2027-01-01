using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Name tag above other players. Uses <see cref="NetworkedPlayerController.EffectiveDisplayName"/>, so a stolen
    /// identity reads like the real person, and never hints at which firm anyone works for.
    /// </summary>
    public class PlayerNameplate : MonoBehaviour
    {
        private const float StandingHeight = 2.12f;
        private const float SeatedHeight = 1.72f;
        public const string Dave = "Dave";

        /// <summary>The same for everyone. Knowing who belongs here is the players' job.</summary>
        private static readonly Color NameColor = new Color(0.95f, 0.93f, 0.87f);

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
            if (DayEventManager.Is(DayEvent.EveryoneIsDave))
            {
                shownName = Dave;
            }

            bool waiting = MatchLoopManager.Instance != null && MatchLoopManager.Instance.currentPhase == MatchPhase.Lobby;
            _tag.Set(_player.isBot && waiting ? shownName + " (bot)" : shownName, NameColor);
            _tag.SetSize(VictoryStage.IsShowing ? 0.72f : 1f);
            _tag.SetHeight((_player.isSeatedAtDesk ? SeatedHeight : StandingHeight) + (DayEventManager.Is(DayEvent.BigHeads) ? 0.72f : 0f) - (DayEventManager.Is(DayEvent.TinyBosses) && _player.role == FirmRole.Boss && !_player.isSeatedAtDesk ? 0.9f : 0f));
            _tag.SetHidden(!_player.IsSeenFromOutside || (_bonk != null && _bonk.isKnockedOut));
        }
    }
}
