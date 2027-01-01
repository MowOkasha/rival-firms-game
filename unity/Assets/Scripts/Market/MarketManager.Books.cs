using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Who may see whose money. Everybody knows their own firm's. The rivals' has to be stolen: by standing in their
    /// office, or by winning a hack. Nothing is sent to a client that hasn't earned it.
    /// </summary>
    public partial class MarketManager
    {
        public const float RevealSeconds = 60f;

        private readonly Dictionary<FirmId, double> _revealUntil = new Dictionary<FirmId, double>();
        private readonly Dictionary<int, FirmFinanceState> _sentOwn = new Dictionary<int, FirmFinanceState>();
        private readonly Dictionary<int, FirmFinanceState> _sentRival = new Dictionary<int, FirmFinanceState>();

        // What this client last saw of the rivals.
        private FirmFinanceState _rivalBooks;
        private bool _rivalKnown;
        private float _rivalSeenAt;

        /// <summary>Are the rivals' books open to the local player right now?</summary>
        public bool RivalLive { get; private set; }

        public float SecondsSinceRivalSeen => Time.time - _rivalSeenAt;

        /// <summary>What the local player knows a firm to be worth. May be old news for the rivals.</summary>
        public bool TryGetWorth(FirmId firm, out float worth)
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (local == null || local.firmId == firm)
            {
                worth = GetFirmFinance(firm).netWorth;
                return true;
            }

            worth = _rivalBooks.netWorth;
            return _rivalKnown && _rivalBooks.firmId == firm;
        }

        /// <summary>The rivals' books as last seen by the local player.</summary>
        public FirmFinanceState RivalBooks => _rivalBooks;

        /// <summary>Opens the other firm's books to everyone at this one for a while.</summary>
        [Server]
        public void ServerRevealRivalTo(FirmId firm, float seconds = RevealSeconds)
        {
            _revealUntil[firm] = NetworkTime.time + seconds;
        }

        [Server]
        public bool ServerFirmSeesRival(FirmId firm) => _revealUntil.TryGetValue(firm, out double until) && NetworkTime.time < until;

        [Server]
        private bool ServerMaySeeRival(NetworkedPlayerController player)
        {
            return ServerFirmSeesRival(player.firmId)
                || OfficeZones.IsInsideOffice(GetOppositeFirm(player.firmId), player.transform.position)
                || (MatchLoopManager.Instance != null && MatchLoopManager.Instance.currentPhase == MatchPhase.MatchOver);
        }

        [Server]
        private void ServerShareBooks()
        {
            if (FirmFinances.Count < 2)
            {
                return;
            }

            foreach (NetworkConnectionToClient conn in NetworkServer.connections.Values)
            {
                if (conn == null || !conn.isReady || conn.identity == null
                    || !conn.identity.TryGetComponent(out NetworkedPlayerController player)
                    || GetFirmIndex(player.firmId) < 0)
                {
                    continue;
                }

                FirmFinanceState own = FirmFinances[GetFirmIndex(player.firmId)];
                if (!_sentOwn.TryGetValue(conn.connectionId, out FirmFinanceState sent) || !Same(sent, own))
                {
                    _sentOwn[conn.connectionId] = own;
                    TargetOwnBooks(conn, own);
                }

                bool hadRival = _sentRival.TryGetValue(conn.connectionId, out FirmFinanceState sentRival);
                if (!ServerMaySeeRival(player))
                {
                    if (hadRival)
                    {
                        _sentRival.Remove(conn.connectionId);
                        TargetRivalHidden(conn);
                    }

                    continue;
                }

                FirmFinanceState rival = FirmFinances[GetFirmIndex(GetOppositeFirm(player.firmId))];
                if (!hadRival || !Same(sentRival, rival))
                {
                    _sentRival[conn.connectionId] = rival;
                    TargetRivalBooks(conn, rival);
                }
            }
        }

        private static bool Same(FirmFinanceState a, FirmFinanceState b)
        {
            return a.firmId == b.firmId && a.netWorth == b.netWorth && a.liquidCash == b.liquidCash && a.stockValuation == b.stockValuation
                && a.dayStartNetWorth == b.dayStartNetWorth && a.sharesBean == b.sharesBean && a.sharesAsbs == b.sharesAsbs
                && a.sharesHonk == b.sharesHonk && a.sharesMeat == b.sharesMeat && a.sharesBoom == b.sharesBoom;
        }

        private void ClientResetBooks()
        {
            _rivalKnown = false;
            RivalLive = false;
            if (!isServer)
            {
                FirmFinances.Clear();
                FirmFinances.Add(new FirmFinanceState { firmId = FirmId.FirmA });
                FirmFinances.Add(new FirmFinanceState { firmId = FirmId.FirmB });
            }
        }

        private void KeepOnClient(FirmFinanceState books)
        {
            if (!isServer && GetFirmIndex(books.firmId) >= 0 && FirmFinances.Count == 2)
            {
                FirmFinances[GetFirmIndex(books.firmId)] = books;
            }

            OnMarketUpdated?.Invoke();
        }

        [TargetRpc]
        private void TargetOwnBooks(NetworkConnectionToClient target, FirmFinanceState books)
        {
            if (_rivalBooks.firmId == books.firmId)
            {
                _rivalKnown = false; // Changed sides.
            }

            KeepOnClient(books);
        }

        [TargetRpc]
        private void TargetRivalBooks(NetworkConnectionToClient target, FirmFinanceState books)
        {
            _rivalBooks = books;
            _rivalKnown = true;
            RivalLive = true;
            _rivalSeenAt = Time.time;
            KeepOnClient(books);
        }

        [TargetRpc]
        private void TargetRivalHidden(NetworkConnectionToClient target)
        {
            RivalLive = false;
            _rivalSeenAt = Time.time;
        }

        [ClientRpc]
        private void RpcForgetRival()
        {
            _rivalKnown = false;
            RivalLive = false;
        }
    }
}
