using System.Collections.Generic;
using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RivalFirms
{
    /// <summary>What is written over the results stage: who won, who the mole was, quick signs, New game and Exit.</summary>
    public class VictoryHud : MonoBehaviour
    {
        private const float DetailsAfter = 4.2f;

        private ConnectionHud _connection;
        private float _exitAskedUntil;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            GameObject host = new GameObject("VictoryHud");
            DontDestroyOnLoad(host);
            host.AddComponent<VictoryHud>();
        }

        private static bool Visible => VictoryStage.IsOverHere && MatchLoopManager.Instance != null && NetworkedPlayerController.LocalPlayer != null;

        private void Update()
        {
            if (!Visible || Keyboard.current == null || NetworkedPlayerController.IsAnyUiModalOpen)
            {
                return;
            }

            for (int i = 0; i < HandEmoteMetadata.WholeBody.Length; i++)
            {
                if (Keyboard.current[Key.Digit1 + i].wasPressedThisFrame)
                {
                    Perform(HandEmoteMetadata.WholeBody[i]);
                }
            }
        }

        private static void Perform(HandEmoteType emote)
        {
            if (NetworkedPlayerController.LocalPlayer.TryGetComponent(out HandEmoteController hands))
            {
                hands.CmdPerformEmote(emote);
            }
        }

        private void OnGUI()
        {
            if (!Visible)
            {
                _exitAskedUntil = 0f;
                return;
            }

            MenuGui.Begin();
            MatchLoopManager match = MatchLoopManager.Instance;
            NetworkedPlayerController local = NetworkedPlayerController.LocalPlayer;
            float t = VictoryStage.ShownFor;
            DrawHeadline(match, local, t);

            float rise = Mathf.SmoothStep(0f, 1f, (t - (VictoryStage.InCloseUp ? DetailsAfter : DetailsAfter - 0.8f)) / 0.5f);
            if (match.winningFirm == FirmId.None)
            {
                rise = Mathf.SmoothStep(0f, 1f, t / 0.5f);
            }

            if (rise > 0f)
            {
                DrawDetails(match, (1f - rise) * 340f);
            }
        }

        private static void DrawHeadline(MatchLoopManager match, NetworkedPlayerController local, float t)
        {
            (string title, Color color) = local.matchResult switch
            {
                MatchResult.Won => ("YOU WIN!", MenuGui.Gold),
                MatchResult.Lost => ("YOU LOSE", new Color(0.72f, 0.78f, 0.88f)),
                MatchResult.Tied => ("IT'S A TIE", MenuGui.Cream),
                _ => (string.Empty, MenuGui.Cream)
            };
            if (title.Length == 0)
            {
                return;
            }

            // Lands with a bump.
            float pop = Mathf.Clamp01(t / 0.35f);
            float size = Mathf.Lerp(240f, 158f, 1f - (1f - pop) * (1f - pop));
            Rect at = new Rect(0f, 4f, MenuGui.Width, 180f);
            Color shade = new Color(0f, 0f, 0f, 0.55f * pop);
            MenuGui.Text(new Rect(at.x + 5f, at.y + 6f, at.width, at.height), title, Mathf.RoundToInt(size), shade, MenuGui.Face.Display, TextAnchor.MiddleCenter);
            MenuGui.Text(at, title, Mathf.RoundToInt(size), new Color(color.r, color.g, color.b, pop), MenuGui.Face.Display, TextAnchor.MiddleCenter);

            string line = Explain(match, local);
            float width = MenuGui.TextWidth(line, 26) + 56f;
            MenuGui.Fill(new Rect((MenuGui.Width - width) * 0.5f, 184f, width, 48f), new Color(0.07f, 0.07f, 0.08f, 0.78f * pop), 8f);
            MenuGui.Text(new Rect(0f, 184f, MenuGui.Width, 48f), line, 26, new Color(0.97f, 0.95f, 0.88f, pop), MenuGui.Face.Body, TextAnchor.MiddleCenter);
        }

        private static string Explain(MatchLoopManager match, NetworkedPlayerController local)
        {
            if (match.winningFirm == FirmId.None)
            {
                return "Both firms are worth exactly the same. Nobody gets a bonus.";
            }

            string winner = FirmNames.Get(match.winningFirm);
            string how = match.winReason == WinReason.ClosingBell
                ? $"{winner} is worth more after {match.totalDays} days."
                : $"{winner} took over {FirmNames.Get(match.winningFirm == FirmId.FirmA ? FirmId.FirmB : FirmId.FirmA)}.";
            bool mole = (local.firmId == match.winningFirm) != (local.matchResult == MatchResult.Won);
            return mole ? how + (local.matchResult == MatchResult.Won ? " Your real employer thanks you." : " Your real employer is disappointed.") : how;
        }

        private void DrawDetails(MatchLoopManager match, float down)
        {
            const float height = 262f;
            float top = MenuGui.Height - height + down;
            DrawSigns(top - 78f);
            MenuGui.Fill(new Rect(0f, top, MenuGui.Width, height), MenuGui.Paper);
            MenuGui.Fill(new Rect(0f, top, MenuGui.Width, 5f), MenuGui.Gold);

            float left = MenuGui.Width * 0.5f - 900f;
            DrawMoney(new Rect(left, top + 26f, 480f, 210f));
            MenuGui.Fill(new Rect(left + 520f, top + 30f, 2f, height - 60f), MenuGui.PaperShade);
            DrawReveal(new Rect(left + 560f, top + 26f, 800f, 222f));
            MenuGui.Fill(new Rect(left + 1400f, top + 30f, 2f, height - 60f), MenuGui.PaperShade);
            DrawButtons(new Rect(left + 1440f, top + 34f, 360f, 210f), match);
        }

        private static void DrawSigns(float y)
        {
            HandEmoteType[] signs = HandEmoteMetadata.WholeBody;
            const float width = 168f;
            float total = signs.Length * (width + 12f) + 330f;
            float x = (MenuGui.Width - total) * 0.5f;
            MenuGui.Fill(new Rect(x - 16f, y - 8f, total + 20f, 70f), new Color(0.07f, 0.07f, 0.08f, 0.72f), 10f);
            for (int i = 0; i < signs.Length; i++)
            {
                if (MenuGui.Button(new Rect(x, y, width, 54f), $"{i + 1}  {HandEmoteMetadata.GetDisplayName(signs[i])}", MenuGui.ButtonKind.Secondary, 22))
                {
                    Perform(signs[i]);
                }

                x += width + 12f;
            }

            MenuGui.Text(new Rect(x + 8f, y, 320f, 54f), "Hold T for all signs\nHold Middle Mouse to point", 18, new Color(0.97f, 0.95f, 0.88f), anchor: TextAnchor.MiddleLeft);
        }

        private static void DrawMoney(Rect r)
        {
            MarketManager market = MarketManager.Instance;
            if (market == null)
            {
                return;
            }

            MenuGui.Text(new Rect(r.x, r.y, r.width, 40f), "Final net worth", 32, MenuGui.Ink, MenuGui.Face.Display);
            float a = Mathf.Max(0f, market.GetFirmFinance(FirmId.FirmA).netWorth);
            float b = Mathf.Max(0f, market.GetFirmFinance(FirmId.FirmB).netWorth);
            float most = Mathf.Max(1f, Mathf.Max(a, b));
            DrawBar(new Rect(r.x, r.y + 50f, r.width, 66f), FirmNames.Get(FirmId.FirmA), a, a / most, MenuGui.Navy);
            DrawBar(new Rect(r.x, r.y + 128f, r.width, 66f), FirmNames.Get(FirmId.FirmB), b, b / most, MenuGui.Wine);
        }

        private static void DrawBar(Rect r, string firm, float worth, float share, Color color)
        {
            MenuGui.Text(new Rect(r.x, r.y, r.width, 32f), firm, 22, MenuGui.Ink);
            MenuGui.Text(new Rect(r.x, r.y, r.width, 32f), $"${worth:N0}", 22, MenuGui.Ink, anchor: TextAnchor.UpperRight);
            float grow = Mathf.SmoothStep(0f, 1f, (VictoryStage.ShownFor - DetailsAfter) / 0.9f);
            MenuGui.Fill(new Rect(r.x, r.y + 36f, r.width, 18f), MenuGui.PaperShade, 9f);
            MenuGui.Fill(new Rect(r.x, r.y + 36f, Mathf.Max(18f, r.width * share * grow), 18f), color, 9f);
        }

        private static void DrawReveal(Rect r)
        {
            MenuGui.Text(new Rect(r.x, r.y, r.width, 40f), "Who was the mole?", 32, MenuGui.Wine, MenuGui.Face.Display);
            SecretRoleManager secrets = SecretRoleManager.Instance;
            if (secrets == null)
            {
                return;
            }

            IReadOnlyList<string> lines = secrets.PostMatchRevealLines;
            int size = lines.Count > 4 ? 18 : 21;
            float y = r.y + 48f;
            for (int i = 0; i < lines.Count; i++)
            {
                float tall = MenuGui.TextHeight(lines[i], size, r.width);
                if (y + tall > r.yMax + 4f)
                {
                    break;
                }

                MenuGui.Text(new Rect(r.x, y, r.width, tall), lines[i], size, MenuGui.Ink, wrap: true);
                y += tall + 7f;
            }
        }

        private void DrawButtons(Rect r, MatchLoopManager match)
        {
            bool host = NetworkServer.active;
            if (host)
            {
                if (MenuGui.Button(new Rect(r.x, r.y, r.width, 84f), "New game", MenuGui.ButtonKind.Primary, 30))
                {
                    match.ServerStartMatch();
                    return;
                }
            }
            else
            {
                MenuGui.Fill(new Rect(r.x, r.y, r.width, 84f), MenuGui.PaperShade, 6f);
                string dots = new string('.', 1 + (int)(Time.unscaledTime * 1.5f) % 3);
                MenuGui.Text(new Rect(r.x + 24f, r.y, r.width - 30f, 84f), "Waiting for the host" + dots, 22, MenuGui.InkSoft, anchor: TextAnchor.MiddleLeft);
            }

            bool asked = Time.unscaledTime < _exitAskedUntil;
            if (MenuGui.Button(new Rect(r.x, r.y + 98f, r.width, 62f), asked ? "Press again to exit" : "Exit", asked ? MenuGui.ButtonKind.Danger : MenuGui.ButtonKind.Secondary, 24))
            {
                // Only the host needs asking twice: their exit closes the office for everybody.
                if (host && !asked && NetworkServer.connections.Count > 1 + BotManager.BotCount)
                {
                    _exitAskedUntil = Time.unscaledTime + 3f;
                    return;
                }

                _exitAskedUntil = 0f;
                if (_connection == null)
                {
                    _connection = FindAnyObjectByType<ConnectionHud>();
                }

                if (_connection != null)
                {
                    _connection.Leave();
                }
            }

            if (asked)
            {
                MenuGui.Text(new Rect(r.x, r.y + 164f, r.width, 30f), "This ends the game for everyone.", 18, MenuGui.Wine, anchor: TextAnchor.MiddleCenter);
            }
        }
    }
}
