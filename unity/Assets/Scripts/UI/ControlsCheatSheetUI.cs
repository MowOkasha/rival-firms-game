using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>
    /// Tab / F1 quick-reference controls cheat sheet and role objective overlay.
    /// Shows the local player's current role & objective, a private Double Agent / Double-Double Agent
    /// section when applicable, and the complete controls reference.
    /// </summary>
    public class ControlsCheatSheetUI : MonoBehaviour
    {
        public static ControlsCheatSheetUI Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        public bool IsOpen { get; private set; }

        public void Open()
        {
            IsOpen = true;
        }

        private static readonly (string title, (string key, string what)[] keys)[] Sheets =
        {
            ("GETTING AROUND", new[]
            {
                ("W A S D", "Walk"), ("Shift", "Run"), ("C", "Crouch"), ("E", "Use it. Hold for the wheel, or to fix things"), ("Esc", "Menu"), ("Tab", "This page")
            }),
            ("YOUR HANDS", new[]
            {
                ("Q", "Swap hand and hidden pocket"), ("G", "Drop it"), ("Right click", "Throw it"), ("Left click", "Use it: bonk, zap, spray, light, photo"), ("R", "Drink, smoke, disguise, see photos"),
                ("N", "Night vision goggles on or off"), ("V", "Drag somebody who is knocked out")
            }),
            ("PEOPLE", new[]
            {
                ("Enter", "Say something. People nearby read it"), ("Hold T", "Hand signs and dancing"), ("Middle mouse", "Point at something"), ("M", "Microphone on or off"), ("B", "Burner phone"), ("F", "Slap (Boss)"), ("Y / U", "Yes or no, when somebody asks you (Boss)")
            }),
            ("IN THE MEETING", new[]
            {
                ("Space / X", "Next or previous slide (Boss)"), ("P", "Show a photo on the TV"), ("O", "Call for a new Boss")
            })
        };

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[ControlsCheatSheetUI] Multiple ControlsCheatSheetUI instances detected; keeping latest.", this);
            }

            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            bool isConnected = NetworkClient.isConnected || NetworkServer.active;
            if (!isConnected)
            {
                IsOpen = false;
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || TalkBox.IsTyping)
            {
                return;
            }

            if (keyboard.tabKey.wasPressedThisFrame || keyboard.f1Key.wasPressedThisFrame)
            {
                IsOpen = !IsOpen;
            }
        }

        private void OnGUI()
        {
            GUI.depth = -900;
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            if (!IsOpen || local == null)
            {
                return;
            }

            MenuGui.Begin();
            float w = Mathf.Min(1560f, MenuGui.Width - 60f);
            const float h = 990f;
            Rect page = new Rect((MenuGui.Width - w) * 0.5f, (MenuGui.Height - h) * 0.5f, w, h);
            MenuGui.Fill(new Rect(0f, 0f, MenuGui.Width, MenuGui.Height), new Color(0.02f, 0.03f, 0.05f, 0.66f));
            MenuGui.Sheet(page, "CONTROLS AND YOUR JOB", local.firmId == FirmId.FirmB ? MenuGui.Wine : MenuGui.Navy);
            MenuGui.Text(new Rect(page.xMax - 330f, page.y + 6f, 300f, 62f), "Tab to close", 26, MenuGui.Cream, anchor: TextAnchor.MiddleRight);

            SecretRoleManager secret = SecretRoleManager.Instance;
            bool mole = secret != null && (secret.LocalIsDoubleAgent || secret.LocalIsDoubleDoubleAgent);
            float x = page.x + 34f;
            float inner = w - 68f;
            Rect job = new Rect(x, page.y + 98f, inner, mole ? 218f : 138f);
            MenuGui.Fill(job, MenuGui.PaperShade, 10f);
            string firm = local.firmId == FirmId.None ? "No firm yet" : FirmNames.Get(local.firmId);
            MenuGui.Text(new Rect(job.x + 22f, job.y + 10f, job.width, 44f), $"{FormatRoleName(local.role)} at {firm}", 34, MenuGui.Ink, MenuGui.Face.Display, TextAnchor.MiddleLeft);
            MenuGui.Text(new Rect(job.x + 22f, job.y + 54f, job.width - 44f, 80f), GetRoleObjective(local.role), 22, MenuGui.Ink, wrap: true);
            if (mole)
            {
                Rect card = new Rect(job.x + 14f, job.y + 138f, job.width - 28f, 68f);
                MenuGui.Fill(card, MenuGui.Wine, 8f);
                MenuGui.Text(new Rect(card.x + 18f, card.y, card.width - 36f, card.height), $"SECRET: you really work for {FirmNames.Get(secret.LocalTrueAllegianceFirm)}. Lose money, leak, sabotage. B texts your real Boss, but the buzz can be heard.", 22, MenuGui.Cream, anchor: TextAnchor.MiddleLeft, wrap: true);
            }

            float top = job.yMax + 20f;
            float column = (inner - 30f) * 0.5f;
            float row = mole ? 41f : 46f;
            for (int c = 0; c < 2; c++)
            {
                float y = top;
                float left = x + c * (column + 30f);
                foreach (int i in c == 0 ? new[] { 0, 2 } : new[] { 1, 3 })
                {
                    MenuGui.Text(new Rect(left, y, column, 36f), Sheets[i].title, 30, MenuGui.Wine, MenuGui.Face.Display, TextAnchor.MiddleLeft);
                    y += 38f;
                    foreach ((string key, string what) in Sheets[i].keys)
                    {
                        Rect cap = new Rect(left, y + 2f, 168f, row - 8f);
                        MenuGui.Fill(new Rect(cap.x, cap.y + 3f, cap.width, cap.height), MenuGui.Hex(0x8F8877), 7f);
                        MenuGui.Fill(cap, Color.white, 7f);
                        MenuGui.Text(cap, key, 22, MenuGui.Ink, anchor: TextAnchor.MiddleCenter);
                        MenuGui.Text(new Rect(left + 186f, y, column - 186f, row - 4f), what, 23, MenuGui.Ink, anchor: TextAnchor.MiddleLeft);
                        y += row;
                    }

                    y += 14f;
                }
            }
        }

        private static string FormatRoleName(FirmRole role)
        {
            return role switch
            {
                FirmRole.Boss => "Firm Boss",
                FirmRole.Analyst => "Financial Analyst",
                FirmRole.ITHacker => "IT / Hacker",
                FirmRole.Intern => "Demoted Intern",
                _ => "Employee"
            };
        }

        private static string GetRoleObjective(FirmRole role)
        {
            return role switch
            {
                FirmRole.Boss =>
                    "Be worth more than the rivals after Day 4, or buy them out below $20k. Only you can place calls and puts (Bets.exe), slap staff [F], " +
                    "buy from the tool closet and hand tools to your Saboteur [E]. Listen to your Analysts: their tips win your bets.",
                FirmRole.ITHacker =>
                    "Defend the network when the alarm goes, and hack the rivals to see their money. Restart computers with a virus, " +
                    "scan flagged emails and links, and fix the power faster than anyone.",
                FirmRole.Analyst =>
                    "Trade the candles: buy the dip, sell the top, keep 10% of your profit. Read the emails. Tips are secret, news is public, " +
                    "and links can be viruses, so check the address. Tell the Boss what you know.",
                FirmRole.Intern =>
                    "You can't trade. Earn your job back by putting out a fire, fixing the power, checking an intruder's ID [E] or rescuing a colleague, " +
                    "or go and ask the rival Boss for one. Their receptionist lets Interns in.",
                _ =>
                    $"Join {FirmNames.Get(FirmId.FirmA)} or {FirmNames.Get(FirmId.FirmB)} in the Lobby and help your firm outperform the competition across the 4-day Fiscal Quarter."
            };
        }
    }
}
