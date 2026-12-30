using Mirror;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Minimal IMGUI connection and in-game HUD overlay for Milestone 1.
    /// Provides Host (Local), Join Localhost, Host Steam Lobby, IP input,
    /// connected Firm indicator, controls legend, and interaction prompt.
    /// </summary>
    public class ConnectionHud : MonoBehaviour
    {
        [SerializeField] private RivalFirmsNetworkManager networkManager;
        [SerializeField] private SteamLobby steamLobby;
        [SerializeField] private string addressInput = "localhost";

        private GUIStyle _headerStyle;
        private GUIStyle _promptStyle;
        private GUIStyle _firmLabelStyle;
        private GUIStyle _tooltipStyle;

        private void Awake()
        {
            if (networkManager == null)
            {
                networkManager = GetComponent<RivalFirmsNetworkManager>();
            }

            if (steamLobby == null)
            {
                steamLobby = GetComponent<SteamLobby>();
            }
        }

        private void Start()
        {
            if (networkManager == null)
            {
                networkManager = FindAnyObjectByType<RivalFirmsNetworkManager>();
            }

            if (steamLobby == null)
            {
                steamLobby = FindAnyObjectByType<SteamLobby>();
            }

            if (networkManager != null && !string.IsNullOrWhiteSpace(networkManager.networkAddress))
            {
                addressInput = networkManager.networkAddress;
            }
        }

        private void EnsureStyles()
        {
            if (_headerStyle == null)
            {
                _headerStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 15,
                    fontStyle = FontStyle.Bold
                };
            }

            if (_promptStyle == null)
            {
                _promptStyle = new GUIStyle(GUI.skin.box)
                {
                    fontSize = 14,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
            }

            if (_firmLabelStyle == null)
            {
                _firmLabelStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 14,
                    fontStyle = FontStyle.Bold
                };
            }

            if (_tooltipStyle == null)
            {
                _tooltipStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 11,
                    wordWrap = true
                };
                _tooltipStyle.normal.textColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            }
        }

        private void OnGUI()
        {
            EnsureStyles();

            if (networkManager == null)
            {
                networkManager = FindAnyObjectByType<RivalFirmsNetworkManager>();
                if (networkManager == null)
                {
                    return;
                }
            }

            bool isConnected = NetworkClient.isConnected || NetworkServer.active;
            if (!isConnected)
            {
                DrawDisconnectedPanel();
            }
            else
            {
                DrawConnectedHud();
                DrawCrosshairAndPrompt();
            }
        }

        private void DrawDisconnectedPanel()
        {
            const float width = 290f;
            const float height = 270f;
            Rect panelRect = new Rect(16f, 16f, width, height);

            GUI.Box(panelRect, string.Empty);
            GUILayout.BeginArea(new Rect(panelRect.x + 12f, panelRect.y + 10f, width - 24f, height - 20f));

            GUILayout.Label("Rival Firms — Connect", _headerStyle);
            GUILayout.Space(6f);

            if (NetworkClient.active)
            {
                GUILayout.Label($"Connecting to {networkManager.networkAddress}...");
                GUILayout.Space(6f);
                if (GUILayout.Button("Cancel", GUILayout.Height(28f)))
                {
                    networkManager.StopClient();
                }
                GUILayout.EndArea();
                return;
            }

            if (GUILayout.Button("Host (Local)", GUILayout.Height(30f)))
            {
                if (networkManager.UseLocalTransport())
                {
                    networkManager.StartHost();
                }
            }

            GUILayout.Space(8f);
            GUILayout.Label("Server IP / Address:");
            addressInput = GUILayout.TextField(addressInput);

            if (GUILayout.Button("Join Localhost", GUILayout.Height(30f)))
            {
                if (networkManager.UseLocalTransport())
                {
                    networkManager.networkAddress = string.IsNullOrWhiteSpace(addressInput)
                        ? "localhost"
                        : addressInput.Trim();
                    networkManager.StartClient();
                }
            }

            GUILayout.Space(10f);

            bool steamReady = steamLobby != null && steamLobby.IsSteamAvailable;
            bool prevEnabled = GUI.enabled;
            GUI.enabled = steamReady;

            GUIContent steamButtonContent = new GUIContent(
                "Host Steam Lobby",
                steamReady
                    ? "Create a Friends-Only Steam Lobby via FizzySteamworks."
                    : "Disabled: Steam client is not running or AppID 480 is not initialized.");

            if (GUILayout.Button(steamButtonContent, GUILayout.Height(30f)))
            {
                steamLobby.HostLobby();
            }

            GUI.enabled = prevEnabled;

            if (!steamReady)
            {
                GUILayout.Label("Steam unavailable — start Steam client (AppID 480) to enable Steam lobbies.", _tooltipStyle);
            }
            else if (!string.IsNullOrEmpty(GUI.tooltip))
            {
                GUILayout.Label(GUI.tooltip, _tooltipStyle);
            }

            GUILayout.EndArea();
        }

        private void DrawConnectedHud()
        {
            const float width = 310f;
            const float height = 165f;
            Rect panelRect = new Rect(16f, 16f, width, height);

            GUI.Box(panelRect, string.Empty);
            GUILayout.BeginArea(new Rect(panelRect.x + 12f, panelRect.y + 10f, width - 24f, height - 20f));

            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            FirmId firm = local != null ? local.firmId : FirmId.None;

            string firmText = firm switch
            {
                FirmId.FirmA => "Firm A",
                FirmId.FirmB => "Firm B",
                _ => "Assigning Firm..."
            };

            Color prevColor = _firmLabelStyle.normal.textColor;
            _firmLabelStyle.normal.textColor = firm switch
            {
                FirmId.FirmA => new Color(0.45f, 0.72f, 1f, 1f),
                FirmId.FirmB => new Color(1f, 0.45f, 0.45f, 1f),
                _ => Color.white
            };

            GUILayout.Label($"Your Firm: {firmText}", _firmLabelStyle);
            _firmLabelStyle.normal.textColor = prevColor;

            string mode = NetworkServer.active && NetworkClient.isConnected
                ? "Host"
                : (NetworkServer.active ? "Server" : "Client");
            string transportLabel = networkManager.IsUsingSteamTransport ? "FizzySteamworks" : "KcpTransport";
            GUILayout.Label($"Status: Connected ({mode} / {transportLabel})");

            GUILayout.Space(6f);
            GUILayout.Label("Controls: WASD Move | Shift Sprint | Ctrl/C Crouch");
            GUILayout.Label("E Interact | M Mute Voice | Esc Cursor");

            GUILayout.Space(6f);
            if (local == null || !local.IsCursorLocked)
            {
                GUILayout.BeginHorizontal();
                if (local != null && GUILayout.Button("Resume", GUILayout.Height(24f)))
                {
                    local.SetCursorLocked(true);
                }

                if (GUILayout.Button(NetworkServer.active ? "Stop Host" : "Disconnect", GUILayout.Height(24f)))
                {
                    if (NetworkServer.active && NetworkClient.isConnected)
                    {
                        networkManager.StopHost();
                    }
                    else if (NetworkClient.isConnected)
                    {
                        networkManager.StopClient();
                    }
                    else if (NetworkServer.active)
                    {
                        networkManager.StopServer();
                    }

                    steamLobby?.LeaveLobby();
                }
                GUILayout.EndHorizontal();
            }

            GUILayout.EndArea();
        }

        private void DrawCrosshairAndPrompt()
        {
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (local == null || !local.IsCursorLocked)
            {
                return;
            }

            float cx = Screen.width * 0.5f;
            float cy = Screen.height * 0.5f;

            GUI.Box(new Rect(cx - 2f, cy - 2f, 4f, 4f), string.Empty);

            if (!string.IsNullOrEmpty(local.HoveredPrompt))
            {
                string prompt = $"[E] {local.HoveredPrompt}";
                GUI.Box(new Rect(cx - 120f, cy + 20f, 240f, 28f), prompt, _promptStyle);
            }
        }
    }
}
