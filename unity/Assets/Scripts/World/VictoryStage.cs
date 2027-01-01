using System.Collections.Generic;
using System.Linq;
using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Where everybody goes when a match ends: winners on the gold steps to the left, losers under the cloud to the
    /// right. The host places people, and every machine shows the same stage through its own camera.
    /// Built by StylePassBuilder well away from the office.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class VictoryStage : MonoBehaviour
    {
        public const int SpotsPerSide = 6;
        private const float CloseUpSeconds = 3.4f;
        private const float PullBackSeconds = 1.5f;
        private const float HorizontalFov = 68f;

        [SerializeField] public GameObject content;
        [SerializeField] public GameObject jkWon, coldmanWon, jkLost, coldmanLost;
        [SerializeField] public GameObject partyOnly, gloomOnly;

        [SerializeField] public Camera lens;

        /// <summary>Six per side, best spots first.</summary>
        [SerializeField] public Transform[] winnerSpots, loserSpots;

        public static VictoryStage Instance { get; private set; }

        /// <summary>True on this machine while its player is watching the stage.</summary>
        public static bool IsShowing { get; private set; }

        /// <summary>Seconds since the stage came up.</summary>
        public static float ShownFor => Instance == null ? 99f : IsShowing ? Time.unscaledTime - Instance._shownAt : 0f;

        /// <summary>The match is over on this machine. The test scene has no stage, but still needs the buttons.</summary>
        public static bool IsOverHere => IsShowing || (Instance == null && MatchLoopManager.Instance != null && MatchLoopManager.Instance.currentPhase == MatchPhase.MatchOver);

        public static bool InCloseUp => IsShowing && Instance._closeUp && ShownFor < CloseUpSeconds;

        // Host only.
        private readonly Dictionary<uint, MatchResult> _placed = new Dictionary<uint, MatchResult>();
        private float _nextCheck;

        private float _shownAt;
        private bool _closeUp;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            IsShowing = false;
        }

        private void Awake()
        {
            Instance = this;
            content.SetActive(false);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                IsShowing = false;
            }
        }

        // ------------------------------------------------------------------
        // Host
        // ------------------------------------------------------------------

        /// <summary>Brings everyone over. Called once the result is known.</summary>
        public static void ServerGather()
        {
            if (Instance == null || !NetworkServer.active)
            {
                return;
            }

            Instance._placed.Clear();
            Instance.content.SetActive(true);
            Instance.ServerPlaceNewcomers();
        }

        private void ServerPlaceNewcomers()
        {
            MatchLoopManager match = MatchLoopManager.Instance;
            NetworkedPlayerController[] everyone = NetworkServer.spawned.Values
                .Where(i => i != null)
                .Select(i => i.GetComponent<NetworkedPlayerController>())
                .Where(p => p != null && p.connectionToClient != null && !p.isAway)
                .OrderBy(p => p.role == FirmRole.Boss ? 0 : 1)
                .ThenBy(p => p.netId)
                .ToArray();
            foreach (NetworkedPlayerController player in everyone)
            {
                if (_placed.ContainsKey(player.netId))
                {
                    continue;
                }

                FirmId side = SideOf(player);
                bool tied = match.winningFirm == FirmId.None;
                bool left = tied ? side != FirmId.FirmB : side == match.winningFirm;
                MatchResult result = tied ? MatchResult.Tied : left ? MatchResult.Won : MatchResult.Lost;
                Transform[] spots = left ? winnerSpots : loserSpots;
                int taken = everyone.Count(p => p != player && _placed.ContainsKey(p.netId)
                    && (tied ? SideOf(p) != FirmId.FirmB == left : _placed[p.netId] == result));
                Transform spot = spots[taken % spots.Length];

                if (player.TryGetComponent(out BonkIdentityController bonk))
                {
                    bonk.ServerResetBonkState();
                }

                if (player.TryGetComponent(out PlayerInventory bag))
                {
                    bag.ServerResetInventoryForNewMatch();
                }

                if (player.TryGetComponent(out HackSessionController hack))
                {
                    hack.ServerEndSession();
                }

                _placed[player.netId] = result;
                player.ServerGoOnStage(spot.position, spot.rotation, result, side != player.firmId);
            }
        }

        /// <summary>
        /// A Double Agent wins and loses with the firm they were really working for, unless they were caught: whoever
        /// ends the match as an Intern stays with the firm they're sweeping for.
        /// </summary>
        private static FirmId SideOf(NetworkedPlayerController player)
        {
            return SecretRoleManager.Instance != null && SecretRoleManager.Instance.ServerIsUncaughtMole(player, out FirmId real) ? real : player.firmId;
        }

        // ------------------------------------------------------------------
        // Everyone
        // ------------------------------------------------------------------

        private void Update()
        {
            MatchLoopManager match = MatchLoopManager.Instance;
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            bool over = match != null && match.currentPhase == MatchPhase.MatchOver && (NetworkServer.active || NetworkClient.isConnected);
            bool wanted = over && local != null;
            if (wanted != IsShowing)
            {
                Show(wanted, match, local);
            }

            if (!over && content.activeSelf)
            {
                content.SetActive(false);
            }

            if (over && NetworkServer.active && Time.unscaledTime >= _nextCheck)
            {
                // Someone joining or coming back after the bell still gets a place.
                _nextCheck = Time.unscaledTime + 0.5f;
                ServerPlaceNewcomers();
            }

            if (IsShowing && local.IsCursorLocked && !NetworkedPlayerController.IsAnyUiModalOpen)
            {
                local.SetCursorLocked(false);
            }
        }

        private void Show(bool show, MatchLoopManager match, NetworkedPlayerController local)
        {
            IsShowing = show;
            content.SetActive(show);
            if (local != null)
            {
                local.WatchFromStage(show);
            }

            if (!show)
            {
                if (local != null)
                {
                    local.SetCursorLocked(true);
                }

                return;
            }

            CloseWindows();
            local.LeaveSeatAtOnce();
            local.SetCursorLocked(false);
            Dress(match.winningFirm);
            _shownAt = Time.unscaledTime;
            _closeUp = match.winningFirm != FirmId.None;
            if (GameplaySfxManager.Instance != null && match.winningFirm != FirmId.None)
            {
                StartCoroutine(PlayResult(local));
            }
        }

        private static System.Collections.IEnumerator PlayResult(NetworkedPlayerController local)
        {
            // The result arrives a moment after the phase on some machines.
            for (float wait = 0f; wait < 2f && local != null && local.matchResult == MatchResult.None; wait += Time.unscaledDeltaTime)
            {
                yield return null;
            }

            if (local != null && GameplaySfxManager.Instance != null)
            {
                GameplaySfxManager.Instance.PlayResultLocal(local.matchResult == MatchResult.Won);
            }
        }

        /// <summary>Signs and weather for this result.</summary>
        public void Dress(FirmId winner)
        {
            jkWon.SetActive(winner != FirmId.FirmB);
            coldmanWon.SetActive(winner == FirmId.FirmB);
            jkLost.SetActive(winner == FirmId.FirmB);
            coldmanLost.SetActive(winner != FirmId.FirmB);
            partyOnly.SetActive(winner != FirmId.None);
            gloomOnly.SetActive(winner != FirmId.None);
        }

        private static void CloseWindows()
        {
            if (DeskTerminalUI.Instance != null && DeskTerminalUI.Instance.IsOpen)
            {
                DeskTerminalUI.Instance.Close(false);
            }

            if (ITHackerUI.Instance != null && ITHackerUI.Instance.IsOpen)
            {
                ITHackerUI.Instance.Close(false);
            }

            if (SecurityCameraUI.Instance != null && SecurityCameraUI.Instance.IsOpen)
            {
                SecurityCameraUI.Instance.Close(false);
            }

            if (BurnerPhoneUI.Instance != null && BurnerPhoneUI.Instance.IsOpen)
            {
                BurnerPhoneUI.Instance.Close(false);
            }

            if (PoachOfferUI.Instance != null && PoachOfferUI.Instance.IsOpen)
            {
                PoachOfferUI.Instance.Close(false);
            }

            if (EmoteWheelUI.Instance != null && EmoteWheelUI.Instance.IsOpen)
            {
                EmoteWheelUI.Instance.Close(false);
            }
        }

        /// <summary>Starts close on your own side, then pulls back to show both.</summary>
        private void LateUpdate()
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (!IsShowing || local == null)
            {
                return;
            }

            float side = local.matchResult == MatchResult.Lost ? 1f : -1f;
            float t = ShownFor;
            float back = _closeUp ? Mathf.SmoothStep(0f, 1f, (t - CloseUpSeconds) / PullBackSeconds) : 1f;
            Aim(side, t, back);
        }

        /// <summary>Also used to film the intro.</summary>
        public void Aim(float side, float t, float back)
        {
            Vector3 closeSpot = new Vector3(side * (2.75f + Mathf.Sin(t * 0.3f) * 0.3f), 1.85f, -4.5f + t * 0.10f);
            Vector3 closeLook = new Vector3(side * 2.75f, 1.62f, 0.7f);
            Vector3 wideSpot = new Vector3(Mathf.Sin(t * 0.16f) * 0.22f, 2.35f, -8.3f);
            Vector3 wideLook = new Vector3(0f, 0.86f, 0.7f);
            Vector3 spot = Vector3.Lerp(closeSpot, wideSpot, back);
            Vector3 look = Vector3.Lerp(closeLook, wideLook, back);
            lens.transform.SetPositionAndRotation(
                transform.TransformPoint(spot),
                transform.rotation * Quaternion.LookRotation(look - spot));
            // Both sides stay in view on narrow windows too.
            lens.fieldOfView = Mathf.Clamp(2f * Mathf.Atan(Mathf.Tan(HorizontalFov * 0.5f * Mathf.Deg2Rad) / Mathf.Max(0.5f, lens.aspect)) * Mathf.Rad2Deg, 20f, 90f);
        }
    }
}
