using System.Collections.Generic;
using System.Linq;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Bonk Day. No trading: both firms line up on their own side of the lobby with a mallet each. One hit and you're
    /// out. Bonk everybody on the other team to win a round; two rounds win the prize. Then it's off to the meeting.
    /// </summary>
    public partial class DayEventManager
    {
        public const float BattlePrize = 10000f;
        public const int RoundsToWin = 2;
        private const int MostRounds = 5;
        private const float GetReadySeconds = 5f;
        private const float RoundOverSeconds = 3.5f;
        private const float BattleSeconds = 60f;
        private const float CheerSeconds = 7f;

        public enum BattleStep : byte
        {
            None = 0,
            GetReady = 1,
            Fight = 2,
            Over = 3,
            RoundOver = 4
        }

        [SyncVar] private BattleStep _step;
        [SyncVar] private double _stepEnds;
        [SyncVar] private FirmId _battleWinner;
        [SyncVar] private int _round;
        [SyncVar] private int _winsA;
        [SyncVar] private int _winsB;

        // What people were holding when the whistle went. They get it back.
        private readonly Dictionary<uint, ItemType> _putAway = new Dictionary<uint, ItemType>();

        /// <summary>It is Bonk Day and work hasn't started: no doors, no items, only mallets.</summary>
        public static bool InBattle => Is(DayEvent.BonkDay) && Working && Instance._step != BattleStep.None;

        public static bool BattleIsOn => InBattle && Instance._step == BattleStep.Fight;

        /// <summary>Everybody waits on their line until the whistle.</summary>
        public static bool FeetAreFrozen => InBattle && Instance._step == BattleStep.GetReady;

        public static bool RoundIsOver => InBattle && Instance._step == BattleStep.RoundOver;

        public static int BattleRound => Instance != null ? Instance._round : 0;

        public static int WinsOf(FirmId firm) => Instance == null ? 0 : firm == FirmId.FirmA ? Instance._winsA : Instance._winsB;

        public static bool BattleIsOver => InBattle && Instance._step == BattleStep.Over;

        public static FirmId BattleWinner => Instance != null ? Instance._battleWinner : FirmId.None;

        public static float BattleStepLeft => InBattle ? Mathf.Max(0f, (float)(Instance._stepEnds - NetworkTime.time)) : 0f;

        /// <summary>How many of a firm are still on their feet. Works on every computer.</summary>
        public static int StandingIn(FirmId firm)
        {
            int count = 0;
            foreach (NetworkIdentity identity in (NetworkServer.active ? NetworkServer.spawned : NetworkClient.spawned).Values)
            {
                count += identity != null && identity.TryGetComponent(out NetworkedPlayerController player) && player.firmId == firm && !player.isAway
                    && !identity.GetComponent<BonkIdentityController>().isKnockedOut ? 1 : 0;
            }

            return count;
        }

        [Server]
        private static bool ServerCanBattle() => Everyone().Any(p => p.firmId == FirmId.FirmA) && Everyone().Any(p => p.firmId == FirmId.FirmB);

        [Server]
        private void ServerStartBattle()
        {
            _battleWinner = FirmId.None;
            _round = 1;
            _winsA = _winsB = 0;
            _putAway.Clear();
            foreach (OfficeDoor door in FindObjectsByType<OfficeDoor>())
            {
                door.isOpen = false;
            }

            float wait = GetReadySeconds + (MatchLoopManager.Instance.currentDay <= 1 ? SpawnSpots.IntroSeconds : 0f);
            _step = BattleStep.GetReady;
            _stepEnds = NetworkTime.time + wait;
            MatchLoopManager.Instance.phaseTimeRemaining = wait + BattleSeconds;
            foreach (NetworkedPlayerController player in Everyone())
            {
                PlayerInventory bag = player.GetComponent<PlayerInventory>();
                player.GetComponent<PlayerGadgets>()?.ServerTakeOffGoggles();
                _putAway[player.netId] = bag.visibleHandItem;
                bag.visibleHandItem = ItemType.BonkMallet;
            }

            SpawnSpots.ServerLineUp();
        }

        [Server]
        private void ServerRunBattle()
        {
            switch (_step)
            {
                case BattleStep.GetReady when NetworkTime.time >= _stepEnds:
                    _step = BattleStep.Fight;
                    _stepEnds = NetworkTime.time + BattleSeconds;
                    MatchLoopManager.Instance.phaseTimeRemaining = BattleSeconds + CheerSeconds;
                    GameplaySfxManager.Instance?.RpcPlayClosingBell();
                    break;

                case BattleStep.Fight:
                    ServerHoldTheLines();
                    int a = StandingIn(FirmId.FirmA);
                    int b = StandingIn(FirmId.FirmB);
                    if (a == 0 || b == 0 || NetworkTime.time >= _stepEnds)
                    {
                        ServerEndRound(a, b);
                    }

                    break;

                case BattleStep.RoundOver when NetworkTime.time >= _stepEnds:
                    _round++;
                    _step = BattleStep.GetReady;
                    _stepEnds = NetworkTime.time + GetReadySeconds - 1f;
                    MatchLoopManager.Instance.phaseTimeRemaining = GetReadySeconds + BattleSeconds;
                    foreach (NetworkedPlayerController player in Everyone())
                    {
                        player.GetComponent<BonkIdentityController>().ServerResetBonkState();
                    }

                    SpawnSpots.ServerLineUp();
                    break;

                case BattleStep.Over when NetworkTime.time >= _stepEnds:
                    _step = BattleStep.None;
                    MatchLoopManager.Instance.ServerAdvancePhaseNow();
                    break;
            }
        }

        /// <summary>Late arrivals get a mallet, and nobody wanders off.</summary>
        [Server]
        private static void ServerHoldTheLines()
        {
            foreach (NetworkedPlayerController player in Everyone())
            {
                PlayerInventory bag = player.GetComponent<PlayerInventory>();
                if (bag.visibleHandItem != ItemType.BonkMallet && !player.GetComponent<BonkIdentityController>().isKnockedOut)
                {
                    bag.visibleHandItem = ItemType.BonkMallet;
                }

                if (player.firmId != FirmId.None && !OfficeZones.IsInNeutralZone(player.transform.position))
                {
                    SpawnSpots.ServerPutOnLine(player, (int)player.netId);
                }
            }
        }

        [Server]
        private void ServerEndRound(int a, int b)
        {
            _battleWinner = a > b ? FirmId.FirmA : b > a ? FirmId.FirmB : FirmId.None;
            _winsA += a > b ? 1 : 0;
            _winsB += b > a ? 1 : 0;
            if (Mathf.Max(_winsA, _winsB) >= RoundsToWin || _round >= MostRounds)
            {
                ServerDecide();
                return;
            }

            _step = BattleStep.RoundOver;
            _stepEnds = NetworkTime.time + RoundOverSeconds;
            MatchLoopManager.Instance.phaseTimeRemaining = RoundOverSeconds + 1f;
        }

        [Server]
        private void ServerDecide()
        {
            _battleWinner = _winsA > _winsB ? FirmId.FirmA : _winsB > _winsA ? FirmId.FirmB : FirmId.None;
            _step = BattleStep.Over;
            _stepEnds = NetworkTime.time + CheerSeconds;
            MatchLoopManager.Instance.phaseTimeRemaining = CheerSeconds + 1f;
            MarketManager market = MarketManager.Instance;
            if (_battleWinner == FirmId.None)
            {
                market?.ServerAnnounceHeadline("BONK DAY IS A DRAW. EVERYBODY HAS A HEADACHE.");
                return;
            }

            FirmId losers = _battleWinner == FirmId.FirmA ? FirmId.FirmB : FirmId.FirmA;
            market?.ServerChargeRepair(_battleWinner, -BattlePrize);
            market?.ServerRecordDrama($"{FirmNames.Get(_battleWinner)} bonked everybody at {FirmNames.Get(losers)} and won ${BattlePrize:N0}.");
            market?.ServerAnnounceHeadline($"{FirmNames.GetUpper(_battleWinner)} WIN BONK DAY! +${BattlePrize:N0}");
            MeetingManager.RecordFail(losers, "We lost a fight against accountants.");
            foreach (NetworkedPlayerController player in Everyone().Where(p => p.firmId == _battleWinner))
            {
                if (!player.GetComponent<BonkIdentityController>().isKnockedOut && player.TryGetComponent(out HandEmoteController hands))
                {
                    hands.ServerPerformEmote(HandEmoteType.Cheer);
                }
            }
        }

        /// <summary>One hit and you're out.</summary>
        [Server]
        public void ServerKnockOutOfBattle(NetworkedPlayerController by, NetworkedPlayerController target, Vector3 direction)
        {
            if (!BattleIsOn || !target.TryGetComponent(out BonkIdentityController bonk) || bonk.isKnockedOut)
            {
                return;
            }

            ServerPush(target, direction * 7f + Vector3.up * 3.5f);
            bonk.ServerDaze(600f, keepItem: true);
            string name = string.IsNullOrWhiteSpace(target.displayName) ? "Somebody" : target.displayName;
            by.TargetTradeFeedback(by.connectionToClient, true, $"BONK! {name} is out.");
            by.careerEarnings += 250;
        }

        /// <summary>Everybody up, mallets in, own things back.</summary>
        [Server]
        private void ServerEndBattle()
        {
            _step = BattleStep.None;
            foreach (NetworkedPlayerController player in Everyone())
            {
                player.GetComponent<BonkIdentityController>().ServerResetBonkState();
                PlayerInventory bag = player.GetComponent<PlayerInventory>();
                if (bag.visibleHandItem == ItemType.BonkMallet || bag.visibleHandItem == ItemType.None)
                {
                    bag.visibleHandItem = _putAway.TryGetValue(player.netId, out ItemType mine) ? mine : ItemType.None;
                }
            }

            _putAway.Clear();
        }

        /// <summary>The day is over, one way or another. Called before the meeting and when a match ends.</summary>
        [Server]
        public void ServerDayIsOver()
        {
            if (_today == DayEvent.BonkDay && _putAway.Count > 0)
            {
                ServerEndBattle();
            }
        }
    }
}
