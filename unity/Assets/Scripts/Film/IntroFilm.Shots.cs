#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace RivalFirms.Film
{
    /// <summary>The script of the intro, shot by shot.</summary>
    public partial class IntroFilm
    {
        private static readonly Color BossColor = MenuGui.Hex(0xB98A1E);
        private static readonly Color AnalystColor = MenuGui.Hex(0x2B5FA8);
        private static readonly Color ItColor = MenuGui.Hex(0x2F8A5B);
        private static readonly Color InternColor = MenuGui.Hex(0xC4622A);
        private static readonly Color SaboteurColor = MenuGui.Hex(0xA02834);
        private static readonly Color MoleColor = MenuGui.Hex(0x6A3F94);
        private static readonly Color ToolColor = MenuGui.Hex(0x3A3F47);

        private void Add(string name, float seconds, Func<IEnumerator> prepare, Action<float> frame, Action<float> draw, params (float, string, float)[] sounds)
        {
            _shots.Add(new Shot { Name = name, Seconds = seconds, Prepare = prepare, Frame = frame, Draw = draw, Sounds = sounds });
        }

        private void AddEyes(string name, float seconds, Func<IEnumerator> prepare, Action<float> frame, Action<float> draw, params (float, string, float)[] sounds)
        {
            Add(name, seconds, prepare, frame, draw, sounds);
            _shots[^1].ThroughEyes = true;
        }

        private static IEnumerator Do(Action what)
        {
            what();
            yield return null;
        }

        private void BuildShots()
        {
            Opening();
            Boss();
            Analyst();
            Hacker();
            Intern();
            Saboteur();
            DoubleAgent();
            Tools();
            Events();
            Ending();
        }

        // ------------------------------------------------------------------
        // Welcome and goal
        // ------------------------------------------------------------------

        private void StaffDesks(bool jk)
        {
            (NetworkedPlayerController who, string desk)[] staff = jk
                ? new[] { (_jkAnalyst, "AnalystDesk_1"), (_jkTrader, "AnalystDesk_2"), (_jkIntern, "AnalystDesk_3"), (_jkExtra, "AnalystDesk_4") }
                : new[] { (_csAnalyst, "AnalystDesk_1"), (_csTrader, "AnalystDesk_2"), (_csIntern, "AnalystDesk_3"), (_csExtra, "AnalystDesk_4") };
            foreach ((NetworkedPlayerController who, string desk) in staff)
            {
                Seat(who, desk, jk);
            }
        }

        private void Opening()
        {
            Add("01_welcome", 4.2f,
                () => Do(() =>
                {
                    Put(_jkBoss, new Vector3(-1.05f, 0.08f, -5.2f), 90f);
                    Put(_csBoss, new Vector3(1.05f, 0.08f, -5.2f), 270f);
                    Put(_jkAnalyst, new Vector3(-2.3f, 0.08f, -4.3f), 100f);
                    Put(_jkIt, new Vector3(-2.25f, 0.08f, -3.1f), 100f);
                    Put(_csAnalyst, new Vector3(2.3f, 0.08f, -4.3f), 260f);
                    Put(_csIt, new Vector3(2.25f, 0.08f, -3.1f), 260f);
                }),
                t =>
                {
                    Glide(t, new Vector3(0f, 1.75f, -9.5f), new Vector3(0f, 1.6f, -8.7f), new Vector3(0f, 1.55f, -5f), new Vector3(0f, 1.5f, -5f), 46f);
                    At(t, 0.3f, () => _jkBoss.GetComponent<HandEmoteController>().ServerPointAt(_csBoss.transform.position + Vector3.up * 1.5f));
                    At(t, 1.9f, () => _csBoss.GetComponent<HandEmoteController>().ServerPointAt(_jkBoss.transform.position + Vector3.up * 1.5f));
                    At(t, 2.4f, () => Sign(_jkAnalyst, HandEmoteType.ThumbsDown));
                },
                t =>
                {
                    float show = Ease(t, 0.15f, 0.4f);
                    MenuGui.Fill(new Rect(0f, 0f, MenuGui.Width, MenuGui.Height), new Color(0f, 0f, 0f, 1f - Ease(t, 0f, 0.5f)));
                    ShadeTop(520f, 0.88f * show);
                    MenuGui.Text(new Rect(0f, 48f, MenuGui.Width, 70f), "Welcome to", 62, Fade(MenuGui.Cream, show), MenuGui.Face.Display, TextAnchor.MiddleCenter);
                    Logo(112f, 210, show);
                    if (t > 1.5f)
                    {
                        Caption(t - 1.5f, null, default, "Two firms. One hallway. Nobody's honest.");
                    }
                });

            Add("02_jkmorgan", 2.6f, () => Do(() => StaffDesks(true)),
                t => Glide(t, new Vector3(-10.6f, 2.4f, 3.3f), new Vector3(-11.3f, 2.25f, 2.8f), new Vector3(-13.5f, 0.9f, -3.5f), new Vector3(-14f, 0.9f, -3.5f), 56f),
                t => Caption(t, "JK Morgan", MenuGui.Navy, "Old money. Older computers."));

            Add("03_coldman", 2.6f, () => Do(() => StaffDesks(false)),
                t => Glide(t, new Vector3(10.6f, 2.4f, 3.3f), new Vector3(11.3f, 2.25f, 2.8f), new Vector3(13.5f, 0.9f, -3.5f), new Vector3(14f, 0.9f, -3.5f), 56f),
                t => Caption(t, "Coldman Snacks", MenuGui.Wine, "New money. No morals."));

            Add("04_how", 3.4f,
                () => Do(() =>
                {
                    Put(_csIt, new Vector3(-2.1f, 0.08f, 12.5f), 180f);
                    Put(_jkAnalyst, new Vector3(-2.1f, 0.08f, 11.15f), 0f);
                }),
                t =>
                {
                    Glide(t, new Vector3(1.9f, 1.7f, 11.8f), new Vector3(1.4f, 1.65f, 11.8f), new Vector3(-2.1f, 1.45f, 11.8f), new Vector3(-2.1f, 1.45f, 11.8f), 46f);
                    At(t, 0.5f, () => Say(_jkAnalyst, "HONK goes up at noon. They don't know."));
                    At(t, 1.9f, () => Sign(_csIt, HandEmoteType.Shhh));
                },
                t => Caption(t, null, default, "Each firm gets different secrets. Steal theirs."));

            Add("05_goal", 5.4f, () => Do(() => StaffDesks(true)),
                t => Glide(t, new Vector3(-13.2f, 1.9f, -1.9f), new Vector3(-13.2f, 1.95f, -2.5f), new Vector3(-13.2f, 1.9f, -9f), new Vector3(-13.2f, 1.9f, -9f), 50f),
                Goal, (0.1f, "emailDing", 0.5f), (4.35f, "megaBetChime", 0.6f));
        }

        private static void ShadeTop(float height, float alpha)
        {
            // Whole pixels, or the bands overlap and show up as stripes.
            const float band = 5f;
            for (float y = 0f; y < height; y += band)
            {
                float down = 1f - y / height;
                MenuGui.Fill(new Rect(0f, y, MenuGui.Width, band), new Color(0.03f, 0.03f, 0.04f, alpha * down));
            }
        }

        private static void Logo(float y, int size, float alpha)
        {
            string[] words = { "STOCK ", "& ", "AWE" };
            float total = words.Sum(w => MenuGui.TextWidth(w, size, MenuGui.Face.Display));
            float x = (MenuGui.Width - total) * 0.5f;
            foreach (string word in words)
            {
                float width = MenuGui.TextWidth(word, size, MenuGui.Face.Display);
                MenuGui.Text(new Rect(x + 6f, y + 7f, width + 30f, size * 1.15f), word, size, new Color(0f, 0f, 0f, 0.55f * alpha), MenuGui.Face.Display, TextAnchor.MiddleLeft);
                MenuGui.Text(new Rect(x, y, width + 30f, size * 1.15f), word, size, Fade(word[0] == '&' ? MenuGui.Gold : MenuGui.Cream, alpha), MenuGui.Face.Display, TextAnchor.MiddleLeft);
                x += width;
            }
        }

        private static void Goal(float t)
        {
            float show = Ease(t, 0f, 0.3f);
            MenuGui.Fill(new Rect(0f, 0f, MenuGui.Width, MenuGui.Height), new Color(0.05f, 0.05f, 0.06f, 0.55f * show));
            Rect card = new Rect(MenuGui.Width * 0.5f - 640f, 190f + (1f - show) * 60f, 1280f, 660f);
            MenuGui.Sheet(card, "THE GOAL", MenuGui.Navy);
            MenuGui.Text(new Rect(card.x, card.y + 104f, card.width, 90f), "Be worth more than your rival after 4 days.", 62, MenuGui.Ink, MenuGui.Face.Display, TextAnchor.MiddleCenter);
            float day = Mathf.Clamp((t - 0.7f) / 0.75f, 0f, 4f);
            float a = 100f + day * 9f + Mathf.Sin(day * 2.4f) * 9f;
            Race(new Rect(card.x + 90f, card.y + 226f, card.width - 180f, 96f), "JK Morgan", a, MenuGui.Navy);
            Race(new Rect(card.x + 90f, card.y + 350f, card.width - 180f, 96f), "Coldman Snacks", -1f, MenuGui.Wine);
            for (int i = 0; i < 4; i++)
            {
                bool now = day >= i;
                Rect box = new Rect(card.center.x - 370f + i * 190f, card.y + 478f, 170f, 52f);
                MenuGui.Fill(box, now ? MenuGui.Gold : MenuGui.PaperShade, 8f);
                MenuGui.Text(new Rect(box.x, box.y + 2f, box.width, box.height), $"Day {i + 1}", 34, now ? MenuGui.Ink : MenuGui.InkSoft, MenuGui.Face.Display, TextAnchor.MiddleCenter);
            }

            float also = Ease(t, 3.9f, 0.3f);
            MenuGui.Text(new Rect(card.x, card.y + 556f, card.width, 70f), "Or buy them out early.", 50, Fade(MenuGui.Wine, also), MenuGui.Face.Display, TextAnchor.MiddleCenter);
        }

        private static void Race(Rect r, string firm, float worth, Color color)
        {
            MenuGui.Text(new Rect(r.x, r.y, r.width, 46f), firm, 38, MenuGui.Ink, MenuGui.Face.Display);
            MenuGui.Text(new Rect(r.x, r.y, r.width, 46f), worth < 0f ? "???" : $"${Mathf.Round(worth * 10f) * 100f:N0}", 38, MenuGui.Ink, MenuGui.Face.Display, TextAnchor.UpperRight);
            MenuGui.Fill(new Rect(r.x, r.y + 52f, r.width, 34f), MenuGui.PaperShade, 17f);
            if (worth < 0f)
            {
                MenuGui.Text(new Rect(r.x, r.y + 50f, r.width, 36f), "You can't see their money. Send a spy or hack them.", 30, MenuGui.Wine, MenuGui.Face.Display, TextAnchor.MiddleCenter);
                return;
            }

            MenuGui.Fill(new Rect(r.x, r.y + 52f, r.width * Mathf.Clamp01((worth - 60f) / 90f), 34f), color, 17f);
        }

        // ------------------------------------------------------------------
        // Character cards
        // ------------------------------------------------------------------

        private static readonly Vector3 Studio = new Vector3(0f, -300f, 0f);
        private CharacterVisual _model;
        private Transform _modelHand;

        /// <summary>A portrait on the left and what they do on the right.</summary>
        private void Card(string name, string title, string intro, Color color, CharacterLook look, ItemType item, Action<CharacterVisual, Transform, float> pose, params string[] jobs)
        {
            Add(name, 1.9f + jobs.Length * 0.62f,
                () => Do(() => BuildStudio(color, look, item)),
                t =>
                {
                    Look(Studio + new Vector3(-0.62f + t * 0.012f, 1.34f, 2.75f - t * 0.03f), Studio + new Vector3(-0.62f, 1.28f, 0f), 34f);
                    _model.transform.localPosition = Vector3.zero;
                    pose(_model, _modelHand, t);
                },
                t =>
                {
                    float x = MenuGui.Width * 0.5f - 40f;
                    float show = Ease(t, 0.05f, 0.3f);
                    MenuGui.Text(new Rect(x + (1f - show) * 50f, 176f, 940f, 60f), intro, 46, Fade(MenuGui.Cream, show * 0.85f), MenuGui.Face.Display, TextAnchor.MiddleLeft);
                    MenuGui.Text(new Rect(x + 5f + (1f - show) * 50f, 236f, 940f, 170f), title, 150, new Color(0f, 0f, 0f, 0.4f * show), MenuGui.Face.Display, TextAnchor.MiddleLeft);
                    MenuGui.Text(new Rect(x + (1f - show) * 50f, 230f, 940f, 170f), title, 150, Fade(MenuGui.Cream, show), MenuGui.Face.Display, TextAnchor.MiddleLeft);
                    for (int i = 0; i < jobs.Length; i++)
                    {
                        float pop = Ease(t, 0.55f + i * 0.55f, 0.25f);
                        float y = 440f + i * 112f;
                        MenuGui.Fill(new Rect(x + (1f - pop) * 60f, y, 820f, 92f), new Color(0.07f, 0.07f, 0.08f, 0.62f * pop), 10f);
                        MenuGui.Fill(new Rect(x + (1f - pop) * 60f, y, 12f, 92f), Fade(MenuGui.Gold, pop), 5f);
                        MenuGui.Text(new Rect(x + 42f + (1f - pop) * 60f, y + 3f, 770f, 92f), jobs[i], 52, Fade(MenuGui.Cream, pop), MenuGui.Face.Display, TextAnchor.MiddleLeft);
                    }
                },
                Enumerable.Range(0, jobs.Length).Select(i => (0.55f + i * 0.55f, "uiClickClip", 0.55f)).ToArray());
        }

        private void BuildStudio(Color color, CharacterLook look, ItemType item)
        {
            GameObject set = new GameObject("Studio");
            set.transform.position = Studio;
            _props.Add(set);
            _model = CharacterVisual.Spawn(set.transform);
            _model.ApplyLook(look);
            _modelHand = null;
            if (item != ItemType.None)
            {
                _modelHand = new GameObject("Held").transform;
                _modelHand.SetParent(_model.transform, false);
                ItemVisuals.Show(_modelHand, item);
            }

            Material paint = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            paint.SetColor("_BaseColor", Color.Lerp(color, Color.black, 0.12f));
            paint.SetFloat("_Smoothness", 0f);
            foreach ((Vector3 at, Vector3 size) in new[] { (new Vector3(0f, 2f, -2.2f), new Vector3(16f, 9f, 0.1f)), (new Vector3(0f, -0.05f, 0f), new Vector3(16f, 0.1f, 9f)) })
            {
                GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(wall.GetComponent<Collider>());
                wall.transform.SetParent(set.transform, false);
                wall.transform.localPosition = at;
                wall.transform.localScale = size;
                wall.GetComponent<Renderer>().sharedMaterial = paint;
            }

            foreach ((Vector3 at, float power, Color tint) in new[]
            {
                (new Vector3(1.9f, 3.0f, 3.2f), 9f, new Color(1f, 0.94f, 0.84f)), (new Vector3(-2.2f, 1.8f, 1.8f), 3.2f, new Color(0.82f, 0.9f, 1f)),
                (new Vector3(0f, 2.9f, -1.3f), 4f, Color.white)
            })
            {
                Light light = new GameObject("Light").AddComponent<Light>();
                light.transform.SetParent(set.transform, false);
                light.transform.localPosition = at;
                light.type = LightType.Point;
                light.range = 8f;
                light.intensity = power;
                light.color = tint;
            }
        }

        private static void HoldAt(CharacterVisual body, Transform hand, Vector3 at, Quaternion turn)
        {
            hand.SetLocalPositionAndRotation(at, turn);
            body.ReachArm(false, hand.position - Vector3.up * 0.02f);
        }

        private static CharacterLook As(string name, FirmId firm, FirmRole role) => new CharacterLook { name = name, firm = firm, role = role };

        // ------------------------------------------------------------------
        // Boss
        // ------------------------------------------------------------------

        private void Boss()
        {
            Card("10_boss", "THE BOSS", "You can be", BossColor, As("Richard", FirmId.FirmA, FirmRole.Boss), ItemType.None,
                (body, hand, t) =>
                {
                    body.PoseStanding(0f, 0f, Mathf.Sin(t * 2f));
                    float jab = Mathf.Max(0f, Mathf.Sin(t * 7f));
                    body.PointArm(false, body.transform.TransformPoint(new Vector3(-0.35f, 1.35f + jab * 0.14f, 1.9f)), 1f);
                    body.SetPointing(false, true);
                    body.ReachArm(true, body.transform.TransformPoint(new Vector3(-0.28f, 0.95f, 0.08f)));
                },
                "Bet borrowed money", "Buy the tools", "Slap lazy staff", "Run the meeting");

            AddEyes("11_boss_bet", 3.6f, BetDesk,
                t =>
                {
                    LookAtMonitor(t, new Vector2(0.5f, 0.3f), 1.06f);
                    At(t, 1.2f, () => _jkBoss.CmdPlaceOption(2, OptionKind.Call, MarketManager.BossOptionMaxStake));
                    if (t > 1.5f)
                    {
                        Price(2, 41f + 15f * Ease(t, 1.5f, 1.6f));
                        SetCandleEnd(Time.time < _candle ? float.MaxValue : 0f);
                        _candle = Time.time < _candle ? _candle : Time.time + 0.24f;
                    }
                },
                t =>
                {
                    PointerOnGlass(t, (0f, 0.5f, 0.45f, false), (1.2f, 0.452f, 0.084f, true), (2.6f, 0.56f, 0.28f, false));
                    Caption(t, "Boss", BossColor, t < 1.9f ? "Bet money you don't have..." : "...and win 5 times the move. Or lose it all.", top: true);
                }, (1.2f, "uiClickClip", 1f), (1.3f, "megaBetChime", 0.9f));

            Add("12_boss_slap", 2.5f,
                () => Do(() =>
                {
                    Put(_jkTrader, new Vector3(-13.1f, 0.08f, 2.0f), 90f);
                    Sign(_jkTrader, HandEmoteType.Dance);
                    Solid(_jkTrader);
                }),
                t =>
                {
                    Glide(t, new Vector3(-11.2f, 1.75f, -1.1f), new Vector3(-11.3f, 1.7f, -0.7f), new Vector3(-12.3f, 1.35f, 2f), new Vector3(-12.4f, 1.35f, 2f), 54f);
                    Walk(_jkBoss, new Vector3(-9.4f, 0.08f, 2f), new Vector3(-11.95f, 0.08f, 2f), t / 1.05f);
                    At(t, 1.05f, () => _jkBoss.GetComponent<PlayerProceduralAnimator>().TriggerActionSwing());
                    At(t, 1.15f, () => _jkBoss.GetComponent<SlapController>().ServerAttemptSlap());
                    At(t, 1.25f, () => { Sign(_jkTrader, HandEmoteType.None); Say(_jkTrader, "Yes Boss! Working!"); });
                    if (t > 1.2f)
                    {
                        float back = Mathf.Clamp01((t - 1.2f) / 0.25f);
                        _jkTrader.transform.position = new Vector3(-13.1f - Mathf.Sin(back * Mathf.PI * 0.5f) * 0.45f, 0.08f + Mathf.Sin(back * Mathf.PI) * 0.12f, 2f);
                    }
                },
                t => Caption(t, "Boss", BossColor, "Slap lazy staff. They work faster."), (1.2f, "proceduralSlapClip", 1f));

            Add("13_boss_tools", 3.4f,
                () => Do(() =>
                {
                    Put(_jkBoss, new Vector3(-22.0f, 0.08f, -3.35f), 20f);
                    Put(_jkTrader, new Vector3(-20.6f, 0.08f, -3.6f), 285f);
                    SetLeft(ItemType.BonkMallet, 1);
                }),
                t =>
                {
                    Glide(t, new Vector3(-21.0f, 1.75f, -6.9f), new Vector3(-21.2f, 1.7f, -6.4f), new Vector3(-21.7f, 1.3f, -2.6f), new Vector3(-21.6f, 1.3f, -2.6f), 50f);
                    At(t, 0.5f, () => _jkBoss.GetComponent<PlayerProceduralAnimator>().TriggerActionSwing());
                    At(t, 0.7f, () => { Hold(_jkBoss, ItemType.BonkMallet); SetLeft(ItemType.BonkMallet, 0); });
                    if (t > 1.0f)
                    {
                        _jkBoss.transform.rotation = Quaternion.Euler(0f, Mathf.Lerp(20f, 100f, Ease(t, 1.0f, 0.4f)), 0f);
                    }

                    At(t, 1.6f, () => { Hold(_jkBoss, ItemType.None); Hold(_jkTrader, ItemType.BonkMallet); });
                    At(t, 1.8f, () => Say(_jkTrader, "Who do I bonk?"));
                },
                t => Caption(t, "Boss", BossColor, "Buy tools for your Saboteur."), (0.7f, "tradeChime", 0.8f), (1.6f, "uiClickClip", 0.8f));

            Add("14_boss_meeting", 3.8f, Meeting,
                t =>
                {
                    Glide(t, new Vector3(-12.9f, 2.55f, -11.5f), new Vector3(-13.3f, 2.45f, -12.4f), new Vector3(-14.9f, 1.75f, -17.8f), new Vector3(-14.7f, 1.8f, -17.8f), 46f);
                    At(t, 0.9f, () => _jkBoss.GetComponent<HandEmoteController>().ServerPointAt(_jkExtra.transform.position + Vector3.up * 1.1f));
                    At(t, 0.7f, () => Say(_jkBoss, "Explain this, Theo."));
                },
                t => Caption(t, "Boss", BossColor, "Show the clues. Vote out the mole."));
        }

        private float _candle;

        /// <summary>A long fall with a flat bottom: the moment to call it.</summary>
        private IEnumerator BetDesk()
        {
            yield return SitAt("MainBuySellTerminal", FirmRole.Boss);
            SetStock(2);
            DrawHistory(2, x => 62f - 21f * Mathf.SmoothStep(0f, 1f, x * 1.15f) + 2.2f * Mathf.Sin(x * 19f));
            Price(2, 41f);
            yield return null;
        }

        private static void SetStock(int stock)
        {
            typeof(DeskTerminalUI).GetField("_stock", Inside).SetValue(DeskTerminalUI.Instance, stock);
        }

        private static void SetLeft(ItemType item, int left)
        {
            ToolShelfItem shelf = ToolShelfItem.All.First(s => s.ownerFirm == FirmId.FirmA && s.item == item);
            shelf.left = left;
            shelf.display.SetActive(left > 0);
        }

        private IEnumerator Meeting()
        {
            foreach (NetworkedPlayerController actor in _everyone)
            {
                Control(actor, true);
            }

            CaseFile.Note(_jkExtra, "Was near the breaker when the power went", 3);
            CaseFile.Note(_jkExtra, "A strange phone buzzed near them", 2);
            CaseFile.Note(_jkTrader, "Lost $840 on HONK", 1);
            MatchLoopManager.Instance.ServerAdvancePhaseNow();
            yield return null;
            Transform stand = MatchLoopManager.Instance.PodiumSpotOf(FirmId.FirmA);
            Put(_jkBoss, new Vector3(stand.position.x, 0.08f, stand.position.z), stand.eulerAngles.y);
            foreach (NetworkedPlayerController actor in _everyone.Where(a => a.role != FirmRole.Boss))
            {
                MeetingSeat.All.FirstOrDefault(s => s.ownerFirm == actor.firmId && s.IsFree)?.ServerInteract(actor);
            }

            yield return new WaitForSeconds(0.6f);
            MeetingManager.Instance.ServerStartMeeting(_jkBoss);
            yield return new WaitForSeconds(0.6f);
            for (int i = 0; i < 5; i++)
            {
                MeetingManager.Instance.ServerTurnSlide(_jkBoss, true);
                yield return new WaitForSeconds(0.6f);
            }

            DressCast();

            Transform podium = MatchLoopManager.Instance.PodiumSpotOf(FirmId.FirmA);
            Put(_jkBoss, new Vector3(podium.position.x, 0.08f, podium.position.z), podium.eulerAngles.y);
        }

        /// <summary>Sits the local player at a real computer, seen through their own eyes.</summary>
        private IEnumerator SitAt(string desk, FirmRole role)
        {
            NetworkedPlayerController me = _jkBoss;
            me.role = role;
            Component station = Station(desk, true);
            Put(me, new Vector3(station.transform.position.x, 0.1f, station.transform.position.z - 1.3f), 0f);
            me.GetComponent<CharacterController>().enabled = true;
            yield return null;
            ((IInteractable)station).ServerInteract(me);
            yield return new WaitForSeconds(1.0f);
            me.role = role;
        }

        // ------------------------------------------------------------------
        // Analyst
        // ------------------------------------------------------------------

        private void Analyst()
        {
            Card("20_analyst", "THE ANALYST", "You can be", AnalystColor, As("Evelyn", FirmId.FirmA, FirmRole.Analyst), ItemType.CoffeeCup,
                (body, hand, t) =>
                {
                    body.PoseStanding(0f, 0f, Mathf.Sin(t * 2f));
                    HoldAt(body, hand, new Vector3(0.20f, 1.20f + Mathf.Sin(t * 2f) * 0.01f, 0.42f), Quaternion.Euler(0f, 200f, 0f));
                    hand.localScale = Vector3.one * 1.5f;
                    body.SetMood(Mood.Happy);
                },
                "Read secret tips", "Buy the dip", "Tell the Boss what to bet");

            AddEyes("21_analyst_email", 2.8f, () => Mail(),
                t =>
                {
                    LookAtMonitor(t, new Vector2(0.45f, 0.82f), 1.5f);
                    At(t, 0.95f, () => SetTab(DeskTerminalUI.Instance, 1));
                },
                t =>
                {
                    PointerOnGlass(t, (0f, 0.4f, 0.45f, false), (0.95f, 0.046f, 0.824f, true), (1.9f, 0.450f, 0.609f, false));
                    Caption(t, "Analyst", AnalystColor, "Read secret tips.");
                }, (0.2f, "emailDing", 1f), (0.95f, "uiClickClip", 1f));

            AddEyes("22_analyst_buy", 4.4f, TradeDesk,
                t =>
                {
                    LookAtMonitor(t, new Vector2(0.5f, 0.3f), 1.06f);
                    At(t, 1.0f, () => _jkBoss.CmdRequestTrade(2, true, 5000f));
                    At(t, 3.3f, () => _jkBoss.CmdRequestTrade(2, false, 5000f));
                    if (t > 0.05f)
                    {
                        float climb = Ease(t, 1.1f, 2.1f);
                        Price(2, 41f - 2.5f * Mathf.Clamp01(t / 0.9f) + 22f * climb - 4f * Ease(t, 3.4f, 0.8f));
                        bool fresh = Time.time >= _candle;
                        _candle = fresh ? Time.time + 0.30f : _candle;
                        SetCandleEnd(fresh ? 0f : float.MaxValue);
                    }
                },
                t =>
                {
                    PointerOnGlass(t, (0f, 0.5f, 0.4f, false), (1.0f, 0.31f, 0.084f, true), (3.3f, 0.86f, 0.084f, true));
                    Caption(t, "Analyst", AnalystColor, t < 2.3f ? "Buy the dip..." : "...and sell the top.", top: true);
                }, (1.0f, "uiClickClip", 1f), (1.05f, "tradeChime", 1f), (3.3f, "uiClickClip", 1f), (3.35f, "megaBetChime", 1f));

            Add("23_virus", 3.2f,
                () => Do(() =>
                {
                    Seat(_jkAnalyst, "AnalystDesk_1", true);
                    Put(_jkIt, new Vector3(-13.9f, 0.08f, -3.4f), 90f);
                }),
                t =>
                {
                    Glide(t, new Vector3(-9.95f, 1.6f, -3.9f), new Vector3(-9.95f, 1.5f, -4.2f), new Vector3(-11.15f, 1.08f, -5.3f), new Vector3(-11.1f, 1.1f, -5.3f), 58f);
                    At(t, 0.7f, () => Station("AnalystDesk_1", true).GetComponent<DeskTerminalInteractable>().trouble = DeskTrouble.Virus);
                    At(t, 1.0f, () => Say(_jkAnalyst, "I won a prize! Wait. No."));
                    if (t > 1.4f)
                    {
                        Walk(_jkIt, new Vector3(-13.9f, 0.08f, -3.7f), new Vector3(-12.05f, 0.08f, -4.3f), (t - 1.4f) / 0.8f);
                        if (t > 2.2f)
                        {
                            Face(_jkIt, new Vector3(-11f, 0f, -5.5f));
                        }
                    }

                    At(t, 2.3f, () => Sign(_jkIt, HandEmoteType.Facepalm));
                },
                t => Caption(t, "Analyst", AnalystColor, "Careful with links. Some are fake."), (0.7f, "doorDenied", 1f));
        }

        private IEnumerator TradeDesk()
        {
            yield return SitAt("AnalystDesk_1", FirmRole.Analyst);
            SetStock(2);
            DrawHistory(2, x => 60f - 19f * Mathf.SmoothStep(0f, 1f, x * 1.1f) + 3f * Mathf.Sin(x * 17f) * (1f - x));
            Price(2, 41f);
            yield return null;
        }

        private IEnumerator Mail()
        {
            MarketManager.Instance.ServerAnnounceEvent(EmailKind.News, 3, -0.2f, FirmId.FirmA);
            MarketManager.Instance.ServerAnnounceEvent(EmailKind.Tip, 2, 0.4f, FirmId.FirmA);
            yield return SitAt("AnalystDesk_1", FirmRole.Analyst);
            DrawHistory(2, x => 48f - 8f * x + 2.5f * Mathf.Sin(x * 15f));
            SetTab(DeskTerminalUI.Instance, 0);
            yield return null;
        }

        /// <summary>Presses one of a terminal's desktop icons.</summary>
        private static void SetTab(MonoBehaviour terminal, int index)
        {
            FieldInfo field = terminal.GetType().GetField("_pendingTab", BindingFlags.Instance | BindingFlags.NonPublic);
            field.SetValue(terminal, Enum.ToObject(field.FieldType, index));
        }

        // ------------------------------------------------------------------
        // IT
        // ------------------------------------------------------------------

        private void Hacker()
        {
            Card("30_it", "THE IT HACKER", "You can be", ItColor, As("Marcus", FirmId.FirmA, FirmRole.ITHacker), ItemType.Wrench,
                (body, hand, t) =>
                {
                    body.PoseStanding(0f, 0f, Mathf.Sin(t * 2f));
                    HoldAt(body, hand, new Vector3(0.33f, 1.34f + Mathf.Sin(t * 3f) * 0.03f, 0.26f), Quaternion.Euler(-10f, 65f, -14f));
                    body.ReachArm(true, body.transform.TransformPoint(new Vector3(-0.28f, 0.95f, 0.08f)));
                },
                "Fix what breaks", "Clear viruses", "Hack the rivals", "Keep hackers out");

            Add("31_it_fix", 2.8f,
                () => Do(() =>
                {
                    CutPower(true, true);
                    Hold(_jkIt, ItemType.Wrench);
                    Put(_jkIt, new Vector3(-25.75f, 0.08f, 7f), 270f);
                }),
                t =>
                {
                    Glide(t, new Vector3(-24.5f, 1.85f, 9.0f), new Vector3(-24.7f, 1.8f, 8.8f), new Vector3(-26.2f, 1.25f, 6.9f), new Vector3(-26.2f, 1.3f, 6.9f), 58f);
                    At(t, 0.5f, () => _jkIt.GetComponent<PlayerProceduralAnimator>().TriggerActionSwing());
                    At(t, 1.0f, () => _jkIt.GetComponent<PlayerProceduralAnimator>().TriggerActionSwing());
                    At(t, 1.5f, () => { _jkIt.GetComponent<PlayerProceduralAnimator>().TriggerActionSwing(); CutPower(true, false); });
                    At(t, 1.8f, () => Sign(_jkIt, HandEmoteType.ThumbsUp));
                },
                t => Caption(t, "IT", ItColor, "Fix what breaks."), (0.55f, "doorDenied", 0.4f), (1.05f, "doorDenied", 0.4f), (1.55f, "megaBetChime", 0.6f));

            AddEyes("33_it_hack", 4.2f, HackIn,
                t =>
                {
                    HackSessionController hack = _jkBoss.GetComponent<HackSessionController>();
                    LookAtMonitor(t, new Vector2(0.55f, 0.6f), 1.2f);
                    for (int i = 0; i < 4; i++)
                    {
                        float when = 0.9f + i * 0.75f;
                        At(t, when, () =>
                        {
                            hack.ServerPick(hack.ServerCorrectOption);
                            _picks.Add(hack.ServerCorrectOption);
                        });
                    }

                    At(t, 1.35f, () => Rival().ServerPick(Rival().ServerCorrectOption));
                    At(t, 2.45f, () => Rival().ServerPick(Rival().ServerCorrectOption));
                },
                t =>
                {
                    var stops = new System.Collections.Generic.List<(float, float, float, bool)> { (0f, 0.5f, 0.3f, false) };
                    for (int i = 0; i < _picks.Count && i < 4; i++)
                    {
                        stops.Add((0.9f + i * 0.75f, _picks[i] % 2 == 0 ? 0.335f : 0.758f, _picks[i] < 2 ? 0.50f : 0.393f, true));
                    }

                    PointerOnGlass(t, stops.ToArray());
                    Caption(t, "IT", ItColor, t < 2.2f ? "Hack the rivals..." : "...before their IT catches you.");
                }, (0.9f, "uiClickClip", 1f), (1.65f, "uiClickClip", 1f), (2.4f, "uiClickClip", 1f), (3.15f, "uiClickClip", 1f));
        }

        private readonly System.Collections.Generic.List<int> _picks = new System.Collections.Generic.List<int>();

        private HackSessionController Rival() => _csIt.GetComponent<HackSessionController>();

        private IEnumerator HackIn()
        {
            yield return SitAt("IT_Terminal_Monitor", FirmRole.ITHacker);
            SetTab(ITHackerUI.Instance, 1);
            Vector3 theirs = Station("IT_Terminal_Monitor", false).transform.position;
            Put(_csIt, new Vector3(theirs.x, 0.08f, theirs.z - 1f), 0f);
            typeof(HackSessionController).GetMethod("ResetStatics", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
            HackSessionController hack = _jkBoss.GetComponent<HackSessionController>();
            hack.ServerStartBreach();
            Rival().ServerStartDefence();
            _picks.Clear();
            _picks.Add(hack.ServerCorrectOption);
            yield return new WaitForSeconds(0.6f);
        }

        // ------------------------------------------------------------------
        // Intern
        // ------------------------------------------------------------------

        private void Intern()
        {
            Card("40_intern", "THE INTERN", "You can be", InternColor, As("Kyle", FirmId.FirmA, FirmRole.Intern), ItemType.Broom,
                (body, hand, t) =>
                {
                    body.PoseStanding(0f, 0f, Mathf.Sin(t * 2f));
                    HoldAt(body, hand, new Vector3(0.30f, 1.02f, 0.26f), Quaternion.identity);
                    body.LookAt(body.transform.TransformPoint(new Vector3(Mathf.Sin(t * 1.8f) * 1.6f, 1.5f, 2f)), 1f);
                },
                "Ask strangers for ID", "Put out fires", "Earn your job back");

            Add("41_intern_id", 3.2f,
                () => Do(() =>
                {
                    Put(_jkIntern, new Vector3(-12.1f, 0.08f, 2f), 270f);
                    Hold(_jkIntern, ItemType.Broom);
                    _csTrader.GetComponent<PlayerInventory>().ServerApplyStolenIdentity(FirmId.FirmA, "Evelyn", _jkAnalyst.netId);
                }),
                t =>
                {
                    Glide(t, new Vector3(-11.2f, 1.75f, -1.1f), new Vector3(-11.3f, 1.7f, -0.8f), new Vector3(-12.8f, 1.35f, 2f), new Vector3(-12.8f, 1.35f, 2f), 54f);
                    if (t < 0.95f)
                    {
                        Walk(_csTrader, new Vector3(-16.4f, 0.08f, 2f), new Vector3(-13.7f, 0.08f, 2f), t / 0.9f);
                    }

                    At(t, 0.5f, () => Say(_jkIntern, "ID, please."));
                    At(t, 1.7f, () =>
                    {
                        _csTrader.GetComponent<PlayerInventory>().ServerBlowDisguise();
                        Say(_jkIntern, "You're not Evelyn!");
                    });
                    At(t, 1.85f, () => Sign(_csTrader, HandEmoteType.Facepalm));
                },
                t => Caption(t, "Intern", InternColor, "Nobody wears a team colour. Ask for ID."), (1.7f, "doorDenied", 0.9f));

            Add("42_intern_fire", 2.7f,
                () => Do(() =>
                {
                    Fire(true).isOnFire = true;
                    Hold(_jkIntern, ItemType.FireExtinguisher);
                }),
                t =>
                {
                    Glide(t, new Vector3(-8.5f, 1.8f, 6.3f), new Vector3(-8.7f, 1.75f, 6.6f), new Vector3(-10.5f, 1.4f, 9f), new Vector3(-10.5f, 1.4f, 9f), 60f);
                    if (t < 0.85f)
                    {
                        Walk(_jkIntern, new Vector3(-10.6f, 0.08f, 5.2f), new Vector3(-10.55f, 0.08f, 7.9f), t / 0.8f);
                    }
                    else
                    {
                        Face(_jkIntern, new Vector3(-10.5f, 0f, 9.3f));
                    }

                    At(t, 1.0f, () => Spray(_jkIntern, new Vector3(-10.5f, 1.1f, 9.3f)));
                    At(t, 1.9f, () => Fire(true).isOnFire = false);
                    At(t, 2.0f, () => Say(_jkIntern, "The coffee is safe!"));
                },
                t => Caption(t, "Intern", InternColor, "Put out fires before they spread."), (0f, "fireAlarm", 0.45f), (1.0f, "coffeePourClip", 1f));
        }

        private static BreakroomFireInteractable Fire(bool jk) => (BreakroomFireInteractable)Station("Microwave", jk);

        /// <summary>White puffs from the extinguisher.</summary>
        private void Spray(NetworkedPlayerController from, Vector3 at)
        {
            ParticleSystem puff = new GameObject("Spray").AddComponent<ParticleSystem>();
            _props.Add(puff.gameObject);
            puff.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            Vector3 start = from.transform.TransformPoint(new Vector3(0.22f, 1.2f, 0.5f));
            puff.transform.SetPositionAndRotation(start, Quaternion.LookRotation(at - start));
            ParticleSystem.MainModule main = puff.main;
            main.duration = 0.9f;
            main.loop = false;
            main.startLifetime = 0.7f;
            main.startSpeed = 2.6f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.09f);
            main.startColor = new Color(0.72f, 0.75f, 0.80f);
            ParticleSystem.EmissionModule emission = puff.emission;
            emission.rateOverTime = 110f;
            ParticleSystem.ShapeModule shape = puff.shape;
            shape.angle = 15f;
            shape.radius = 0.03f;
            ParticleSystemRenderer look = puff.GetComponent<ParticleSystemRenderer>();
            look.renderMode = ParticleSystemRenderMode.Mesh;
            look.mesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            look.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            puff.Play();
        }

        // ------------------------------------------------------------------
        // Saboteur
        // ------------------------------------------------------------------

        private void Saboteur()
        {
            Card("50_saboteur", "THE SABOTEUR", "You might be voted", SaboteurColor, As("Nina", FirmId.FirmA, FirmRole.Analyst), ItemType.BonkMallet,
                (body, hand, t) =>
                {
                    body.PoseStanding(t * 2.2f, 0.18f, Mathf.Sin(t * 2f));
                    body.torso.localRotation *= Quaternion.Euler(9f, 0f, 0f);
                    HoldAt(body, hand, new Vector3(0.36f, 1.52f + Mathf.Sin(t * 3f) * 0.03f, 0.16f), Quaternion.Euler(-12f, 0f, -16f));
                    body.LookAt(body.transform.TransformPoint(new Vector3(Mathf.Sin(t * 2.2f) * 1.4f, 1.5f, 2f)), 1f);
                },
                "Cut the rival's power", "Start fires", "Bonk people", "Steal their suits");

            Add("51_sab_power", 2.9f,
                () => Do(() =>
                {
                    Hold(_jkTrader, ItemType.WireCutters);
                    Put(_jkTrader, new Vector3(25.75f, 0.08f, 7f), 90f);
                }),
                t =>
                {
                    Glide(t, new Vector3(24.5f, 1.85f, 5.0f), new Vector3(24.7f, 1.8f, 5.2f), new Vector3(26.1f, 1.5f, 7f), new Vector3(26.1f, 1.5f, 7f), 62f);
                    At(t, 0.9f, () => _jkTrader.GetComponent<PlayerProceduralAnimator>().TriggerActionSwing());
                    At(t, 1.05f, () => CutPower(false, true));
                    At(t, 1.6f, () => Say(_jkTrader, "Goodnight, Coldman."));
                },
                t => Caption(t, "Saboteur", SaboteurColor, "Cut the rival's power."), (1.05f, "powerDown", 1f));

            Add("52_sab_dark", 1.9f,
                () => Do(() => StaffDesks(false)),
                t =>
                {
                    Glide(t, new Vector3(10.7f, 2.3f, 3.2f), new Vector3(11.1f, 2.2f, 2.9f), new Vector3(13.5f, 1f, -3.5f), new Vector3(13.5f, 1f, -3.5f), 54f);
                    At(t, 0.35f, () => CutPower(false, true));
                    At(t, 0.7f, () => Say(_csIntern, "Who turned off the lights?!"));
                },
                t => Caption(t, "Saboteur", SaboteurColor, "No lights. No trading."), (0.35f, "powerDown", 0.8f));

            Add("53_sab_bonk", 3.8f,
                () => Do(() =>
                {
                    Hold(_jkTrader, ItemType.BonkMallet);
                    Put(_csAnalyst, new Vector3(13.1f, 0.08f, 2.1f), 90f);
                    Hold(_csAnalyst, ItemType.CoffeeCup);
                    Solid(_csAnalyst);
                }),
                t =>
                {
                    Glide(t, new Vector3(12.7f, 1.75f, -1.35f), new Vector3(12.7f, 1.7f, -0.9f), new Vector3(12.6f, 1.35f, 2.1f), new Vector3(12.9f, 1.2f, 2.1f), 56f);
                    if (t < 1.25f)
                    {
                        Walk(_jkTrader, new Vector3(9.4f, 0.08f, 2.1f), new Vector3(12.0f, 0.08f, 2.1f), t / 1.2f);
                    }

                    At(t, 1.35f, () => _jkTrader.GetComponent<BonkIdentityController>().ServerAttemptBonk());
                    At(t, 2.3f, () => Hold(_jkTrader, ItemType.None));
                    At(t, 2.4f, () => Say(_jkTrader, "I'm Brad now."));
                    if (t > 2.2f)
                    {
                        _jkTrader.transform.rotation = Quaternion.Euler(0f, Mathf.Lerp(90f, 165f, Ease(t, 2.2f, 0.4f)), 0f);
                    }
                },
                t => Caption(t, "Saboteur", SaboteurColor, t < 1.9f ? "Bonk somebody..." : "...and steal their suit."), (1.4f, "proceduralBonkClip", 1f));
        }

        // ------------------------------------------------------------------
        // Double Agent
        // ------------------------------------------------------------------

        private void DoubleAgent()
        {
            Card("60_mole", "THE DOUBLE AGENT", "You might secretly be", MoleColor, As("Theo", FirmId.FirmA, FirmRole.Analyst), ItemType.BurnerPhone,
                (body, hand, t) =>
                {
                    body.PoseStanding(0f, 0f, Mathf.Sin(t * 2f));
                    HoldAt(body, hand, new Vector3(0.20f, 1.30f, 0.42f), Quaternion.Euler(0f, 0f, 8f));
                    hand.localScale = Vector3.one * 1.5f;
                    body.LookAt(body.transform.TransformPoint(new Vector3(Mathf.Sin(t * 1.5f) * 1.9f, 1.5f, 1.6f)), 1f);
                },
                "Work for the other firm", "Do secret missions", "Leave no clues");

            AddEyes("61_mole_phone", 3.0f, Phone,
                t =>
                {
                    At(t, 0.9f, () => _jkBoss.CmdSendBurnerMessage("Back door is open!"));
                    At(t, 1.8f, () => SecretRoleManager.Instance.ServerSendBurnerMessage(_csBoss, "Good. Keep smiling."));
                },
                t =>
                {
                    Pointer(t, (0f, 1300f, 500f, false), (0.9f, 1640f, 720f, true), (2.4f, 1500f, 620f, false));
                    Chat(t - 0.95f, 300f, "You", "Back door is open!", MoleColor);
                    Chat(t - 1.8f, 480f, "Their Boss", "Good. Keep smiling.", MenuGui.Wine);
                    Caption(t, "Double Agent", MoleColor, "Text the rival Boss.");
                }, (0.9f, "uiClickClip", 1f), (1.8f, "emailDing", 0.8f));

            Add("62_mole_door", 3.0f,
                () => Do(() => Put(_jkExtra, new Vector3(-22.6f, 0.08f, 9.0f), 300f)),
                t =>
                {
                    Glide(t, new Vector3(-21.2f, 1.8f, 6.2f), new Vector3(-21.4f, 1.75f, 6.5f), new Vector3(-23.8f, 1.2f, 9.6f), new Vector3(-23.8f, 1.2f, 9.6f), 54f);
                    At(t, 0.3f, () => ((OfficeDoor)Station("FirmA_MaintenanceBackdoor", true)).isOpen = true);
                    At(t, 0.5f, () => { Hold(_csTrader, ItemType.BonkMallet); Sign(_jkExtra, HandEmoteType.Shhh); });
                    if (t > 0.5f)
                    {
                        Walk(_csTrader, new Vector3(-24f, 0.08f, 12.3f), new Vector3(-24f, 0.08f, 7.6f), (t - 0.6f) / 2.2f);
                    }
                },
                t => Caption(t, "Double Agent", MoleColor, "Let their people in."), (0.3f, "doorOpenClip", 1f));

            Add("63_mole_blame", 2.8f,
                () => Do(() =>
                {
                    Put(_jkExtra, new Vector3(-12.9f, 0.08f, 2.2f), 90f);
                    Put(_jkIntern, new Vector3(-10.9f, 0.08f, 2.2f), 270f);
                    Put(_jkBoss, new Vector3(-11.9f, 0.08f, 3.3f), 180f);
                }),
                t =>
                {
                    Glide(t, new Vector3(-11.3f, 1.75f, -1.1f), new Vector3(-11.4f, 1.7f, -0.8f), new Vector3(-11.9f, 1.5f, 2.4f), new Vector3(-11.9f, 1.5f, 2.4f), 54f);
                    At(t, 0.35f, () => { _jkExtra.GetComponent<HandEmoteController>().ServerPointAt(_jkIntern.transform.position + Vector3.up * 1.4f); Say(_jkExtra, "It was Kyle!"); });
                    At(t, 1.2f, () => Say(_jkIntern, "Me?!"));
                    Face(_jkBoss, t < 0.9f ? _jkExtra.transform.position : _jkIntern.transform.position);
                    At(t, 1.7f, () => Sign(_jkIntern, HandEmoteType.Cry));
                },
                t => Caption(t, "Double Agent", MoleColor, "Blame somebody else."));
        }

        private static void Chat(float t, float y, string who, string line, Color color)
        {
            float pop = Ease(t, 0f, 0.2f);
            if (pop <= 0f)
            {
                return;
            }

            float x = MenuGui.Width - 1010f + (1f - pop) * 50f;
            MenuGui.Fill(new Rect(x, y, 600f, 148f), Fade(color, pop), 22f);
            MenuGui.Text(new Rect(x + 32f, y + 12f, 540f, 44f), who, 30, Fade(MenuGui.Gold, pop), MenuGui.Face.Display, TextAnchor.MiddleLeft);
            MenuGui.Text(new Rect(x + 32f, y + 54f, 540f, 76f), line, 58, Fade(MenuGui.Cream, pop), MenuGui.Face.Display, TextAnchor.MiddleLeft);
        }

        private IEnumerator Phone()
        {
            SecretRoleManager.Instance.ServerSetPlayerAllegiance(_jkBoss, true, false, FirmId.FirmB, true);
            _jkBoss.role = FirmRole.Analyst;
            Put(_jkBoss, new Vector3(-18.6f, 0.1f, 2.2f), 105f);
            _jkBoss.GetComponent<CharacterController>().enabled = true;
            Seat(_jkAnalyst, "AnalystDesk_4", true);
            Seat(_jkIntern, "AnalystDesk_3", true);
            yield return new WaitForSeconds(0.3f);
            BurnerPhoneUI.Instance.Open();
            yield return null;
        }

        // ------------------------------------------------------------------
        // Tools
        // ------------------------------------------------------------------

        private void Tools()
        {
            Add("70_tool_camera", 2.2f,
                () => Do(() =>
                {
                    Put(_jkIt, new Vector3(-13.3f, 0.08f, 2.2f), 90f);
                    Hold(_jkIt, ItemType.SpyCamera);
                    Put(_csTrader, new Vector3(-11.0f, 0.08f, 2.2f), 255f);
                    Hold(_csTrader, ItemType.WireCutters);
                }),
                t =>
                {
                    Glide(t, new Vector3(-11.3f, 1.75f, -1.3f), new Vector3(-11.4f, 1.7f, -0.9f), new Vector3(-12.1f, 1.35f, 2.2f), new Vector3(-12.1f, 1.35f, 2.2f), 46f);
                    At(t, 0.7f, () => _jkIt.GetComponent<EvidenceCameraController>().ServerSnapEvidencePhoto());
                    At(t, 0.9f, () => Sign(_csTrader, HandEmoteType.Facepalm));
                },
                t =>
                {
                    float flash = t > 0.7f ? Mathf.Clamp01(1f - (t - 0.7f) / 0.3f) : 0f;
                    MenuGui.Fill(new Rect(0f, 0f, MenuGui.Width, MenuGui.Height), new Color(1f, 1f, 1f, flash * 0.75f));
                    Caption(t, "Tools", ToolColor, "Take photos as proof.");
                }, (0.7f, "shutterClip", 1f));

            Add("71_tool_throw", 2.3f,
                () => Do(() =>
                {
                    Put(_csBoss, new Vector3(9.9f, 0.08f, 2.2f), 90f);
                    Hold(_csBoss, ItemType.CoffeeCup);
                    Put(_jkIt, new Vector3(12.7f, 0.08f, 2.2f), 285f);
                    Solid(_jkIt);
                }),
                t =>
                {
                    Glide(t, new Vector3(12.7f, 1.75f, -1.3f), new Vector3(12.7f, 1.7f, -0.9f), new Vector3(11.5f, 1.3f, 2.2f), new Vector3(11.5f, 1.3f, 2.2f), 58f);
                    At(t, 0.55f, () =>
                    {
                        _csBoss.GetComponent<PlayerProceduralAnimator>().TriggerActionSwing();
                        _csBoss.GetComponent<ThrowController>().ServerThrow((_jkIt.HeadTransform.position - _csBoss.HeadTransform.position).normalized);
                    });
                    At(t, 1.05f, () => Sign(_jkIt, HandEmoteType.Cry));
                },
                t => Caption(t, "Tools", ToolColor, "Throw anything you can carry."), (0.95f, "proceduralSlapClip", 0.7f));

            Add("72_tool_lighter", 3.4f,
                () => Do(() =>
                {
                    Put(_jkAnalyst, new Vector3(-9.15f, 0.08f, 3.2f), 105f);
                    Hold(_jkAnalyst, ItemType.Cigarettes);
                    Put(_jkExtra, new Vector3(-7.75f, 0.08f, 2.35f), 10f);
                    Hold(_jkExtra, ItemType.Lighter);
                }),
                t =>
                {
                    Glide(t, new Vector3(-10.9f, 1.75f, 0.9f), new Vector3(-10.7f, 1.7f, 1.1f), new Vector3(-8.3f, 1.05f, 3.0f), new Vector3(-8.1f, 0.95f, 3.1f), 56f);
                    if (Time.time >= _candle && t < 3.1f)
                    {
                        _candle = Time.time + 0.4f;
                        SmokePuff.Spawn(_jkAnalyst.HeadTransform.position + _jkAnalyst.transform.forward * 0.3f);
                    }

                    At(t, 1.2f, () => _jkExtra.GetComponent<PlayerProceduralAnimator>().TriggerActionSwing());
                    At(t, 1.35f, () => Burn(true));
                    At(t, 1.9f, () => Say(_jkAnalyst, "Theo. Why."));
                },
                t => Caption(t, "Tools", ToolColor, t < 1.3f ? "Take a smoke break..." : "...or burn the place down."), (1.35f, "fireAlarm", 0.5f));

            Add("74_tool_talk", 2.3f,
                () => Do(() =>
                {
                    Put(_csAnalyst, new Vector3(-1.5f, 0.08f, -5.0f), 180f);
                    Put(_jkAnalyst, new Vector3(0f, 0.08f, -5.3f), 180f);
                    Put(_csIt, new Vector3(1.5f, 0.08f, -5.0f), 180f);
                }),
                t =>
                {
                    Glide(t, new Vector3(0f, 1.6f, -9.2f), new Vector3(0f, 1.55f, -8.8f), new Vector3(0f, 1.42f, -5f), new Vector3(0f, 1.42f, -5f), 44f);
                    At(t, 0.1f, () => { Sign(_csAnalyst, HandEmoteType.NyseBuy); Sign(_csIt, HandEmoteType.ThumbsUp); Say(_jkAnalyst, "Trust me. I'm Evelyn."); });
                },
                t => Caption(t, "Tools", ToolColor, "Press Enter to talk. Hold T for signs."));
        }

        private static void Burn(bool lit)
        {
            BinInteractable bin = BinInteractable.All.Where(b => b.ownerFirm == FirmId.FirmA).OrderBy(b => (b.transform.position - new Vector3(-7.45f, 0f, 3.45f)).sqrMagnitude).First();
            bin.isOnFire = lit;
            typeof(BinInteractable).GetMethod("OnFire", Inside).Invoke(bin, new object[] { !lit, lit });
        }

        // ------------------------------------------------------------------
        // A new stupid thing every day
        // ------------------------------------------------------------------

        private NetworkedPlayerController[] Crowd => new[] { _jkAnalyst, _csAnalyst, _jkTrader, _csTrader, _csIt, _jkIt };

        private void Banner(float t, string title)
        {
            float pop = Ease(t, 0f, 0.18f);
            float w = MenuGui.TextWidth(title, 120, MenuGui.Face.Display) + 110f;
            Rect card = new Rect((MenuGui.Width - w) * 0.5f, Mathf.Lerp(-190f, 54f, pop), w, 156f);
            MenuGui.Fill(new Rect(card.x + 8f, card.y + 10f, card.width, card.height), new Color(0f, 0f, 0f, 0.4f), 14f);
            MenuGui.Fill(card, MenuGui.Hex(0xF3C53A), 14f);
            MenuGui.Text(new Rect(card.x, card.y + 4f, card.width, card.height), title, 120, MenuGui.Ink, MenuGui.Face.Display, TextAnchor.MiddleCenter);
        }

        private IEnumerator Line(DayEvent today, Vector3 middle, float gap, float yaw, params NetworkedPlayerController[] who)
        {
            SetEvent(today);
            for (int i = 0; i < who.Length; i++)
            {
                Put(who[i], middle + new Vector3((i - (who.Length - 1) * 0.5f) * gap, 0.08f, i % 2 * 0.5f), yaw);
            }

            yield return new WaitForSeconds(1.1f);
        }

        private void Events()
        {
            Add("75_event_bonk", 3.4f,
                () => Line(DayEvent.BonkDay, new Vector3(0f, 0f, -4.6f), 1.45f, 180f, _jkTrader, _csBoss, _jkIt, _csTrader),
                t =>
                {
                    Glide(t, new Vector3(0f, 1.75f, -9.4f), new Vector3(0f, 1.7f, -8.9f), new Vector3(0f, 1.15f, -4.5f), new Vector3(0f, 1.1f, -4.5f), 48f);
                    NetworkedPlayerController[] cast = { _jkTrader, _csBoss, _jkIt, _csTrader };
                    At(t, 0.02f, () =>
                    {
                        foreach (NetworkedPlayerController actor in cast)
                        {
                            Hold(actor, ItemType.BonkMallet);
                            Solid(actor);
                        }
                    });
                    if (t < 0.9f)
                    {
                        Face(_jkTrader, _csBoss.transform.position);
                        Face(_csTrader, _jkIt.transform.position);
                    }

                    At(t, 0.95f, () => Foam(_jkTrader, _csBoss));
                    At(t, 1.7f, () => Foam(_csTrader, _jkIt));
                    At(t, 2.2f, () => Face(_csTrader, _jkTrader.transform.position));
                    At(t, 2.45f, () => Foam(_csTrader, _jkTrader));
                },
                t =>
                {
                    Banner(t - 1.0f, "BONK DAY");
                    Caption(t, null, default, "And every day, something stupid happens.");
                }, (1.0f, "proceduralBonkClip", 1f), (1.75f, "proceduralBonkClip", 1f), (2.5f, "proceduralBonkClip", 1f));

            Add("76_event_dave", 2.3f, () => Line(DayEvent.EveryoneIsDave, new Vector3(0f, 0f, -4.8f), 0.95f, 180f, Crowd),
                t =>
                {
                    Glide(t, new Vector3(-0.8f, 1.6f, -9.2f), new Vector3(0.8f, 1.6f, -9.0f), new Vector3(0f, 1.3f, -4.8f), new Vector3(0f, 1.3f, -4.8f), 46f);
                    At(t, 0.4f, () => Say(_jkIt, "I'm Dave."));
                    At(t, 0.9f, () => Say(_jkAnalyst, "No, I'm Dave."));
                },
                t => Banner(t, "EVERYONE IS DAVE"), (0.1f, "emailDing", 0.6f));

            Add("77_event_tiny", 2.4f,
                () => Line(DayEvent.TinyBosses, new Vector3(0f, 0f, -4.8f), 1.25f, 180f, _jkTrader, _csBoss, _jkIt),
                t =>
                {
                    Glide(t, new Vector3(0.5f, 1.3f, -8.3f), new Vector3(0.2f, 1.2f, -7.9f), new Vector3(0f, 0.95f, -4.8f), new Vector3(0f, 0.9f, -4.8f), 46f);
                    At(t, 0.3f, () => { _csBoss.GetComponent<HandEmoteController>().ServerPointAt(_jkIt.HeadTransform.position); });
                    At(t, 1.2f, () => Sign(_jkTrader, HandEmoteType.Clap));
                },
                t =>
                {
                    Banner(t, "TINY BOSS DAY");
                    Caption(t, null, default, "Still shouting.");
                }, (0.1f, "emailDing", 0.6f));

            Add("78_event_dance", 3.0f, () => Line(DayEvent.DanceOrDrop, new Vector3(0f, 0f, -4.8f), 1.05f, 180f, Crowd),
                t =>
                {
                    Glide(t, new Vector3(0f, 1.9f, -9.6f), new Vector3(0f, 1.8f, -9.0f), new Vector3(0f, 1.1f, -4.7f), new Vector3(0f, 1.05f, -4.7f), 48f);
                    At(t, 0.1f, () =>
                    {
                        foreach (NetworkedPlayerController dancer in Crowd.Where(d => d != _csTrader && d != _jkIt))
                        {
                            Sign(dancer, HandEmoteType.Dance);
                        }
                    });
                    At(t, 1.0f, () => Say(_jkIt, "I don't dance."));
                    At(t, 2.0f, () =>
                    {
                        _jkIt.GetComponent<BonkIdentityController>().ServerDaze(3f);
                        _csTrader.GetComponent<BonkIdentityController>().ServerDaze(3f);
                    });
                },
                t => Banner(t, "DANCE OR DROP"), (2.0f, "proceduralBonkClip", 1f));

            Add("79_trust", 2.0f,
                () => Do(() =>
                {
                    Put(_jkAnalyst, new Vector3(-12.9f, 0.08f, 2.3f), 90f);
                    Put(_jkIt, new Vector3(-11.1f, 0.08f, 2.3f), 270f);
                    Put(_jkTrader, new Vector3(-12f, 0.08f, 3.2f), 180f);
                }),
                t =>
                {
                    Glide(t, new Vector3(-11.3f, 1.75f, -1.1f), new Vector3(-11.5f, 1.7f, -0.6f), new Vector3(-12f, 1.45f, 2.5f), new Vector3(-12f, 1.45f, 2.5f), 52f);
                    At(t, 0.1f, () =>
                    {
                        _jkAnalyst.GetComponent<HandEmoteController>().ServerPointAt(_jkIt.transform.position + Vector3.up * 1.5f);
                        _jkIt.GetComponent<HandEmoteController>().ServerPointAt(_jkTrader.transform.position + Vector3.up * 1.5f);
                        _jkTrader.GetComponent<HandEmoteController>().ServerPointAt(_jkAnalyst.transform.position + Vector3.up * 1.5f);
                    });
                },
                t => Caption(t, null, default, "Trust nobody. Not even Dave."));
        }

        // ------------------------------------------------------------------
        // Ending
        // ------------------------------------------------------------------

        private static void Foam(NetworkedPlayerController from, NetworkedPlayerController to)
        {
            from.GetComponent<PlayerProceduralAnimator>().TriggerActionSwing();
            to.GetComponent<BonkIdentityController>().ServerDaze(3f, keepItem: true);
        }

        private IEnumerator Stage()
        {
            foreach (NetworkedPlayerController actor in _everyone)
            {
                Control(actor, true);
            }

            _jkBoss.enabled = true;
            MatchLoopManager.Instance.ServerTriggerEarlyEnd(FirmId.FirmA, WinReason.ClosingBell);
            yield return new WaitForSeconds(1.3f);
            UseFilmCamera(true);
            foreach (WorldNameTag tag in FindObjectsByType<WorldNameTag>())
            {
                tag.gameObject.SetActive(false);
            }
        }

        private void Frame(float side, float t, float back)
        {
            VictoryStage stage = VictoryStage.Instance;
            stage.Aim(side, t, back);
            _lens.transform.SetPositionAndRotation(stage.lens.transform.position, stage.lens.transform.rotation);
            _lens.fieldOfView = stage.lens.fieldOfView;
        }

        private void Ending()
        {
            HandEmoteType[] party = { HandEmoteType.Cheer, HandEmoteType.Dance, HandEmoteType.Cheer, HandEmoteType.Clap, HandEmoteType.Dance, HandEmoteType.Cheer };
            HandEmoteType[] gloom = { HandEmoteType.Cry, HandEmoteType.Facepalm, HandEmoteType.Cry, HandEmoteType.Clap, HandEmoteType.Cry, HandEmoteType.Facepalm };
            void Act(int offset)
            {
                for (int i = 0; i < 6; i++)
                {
                    Sign(_everyone[i], party[(i + offset) % 6]);
                    Sign(_everyone[6 + i], gloom[(i + offset) % 6]);
                }
            }

            Add("80_win", 2.7f, Stage,
                t =>
                {
                    Frame(-1f, t, 0f);
                    At(t, 0.05f, () => Act(0));
                },
                t => Caption(t, null, default, "Get rich..."), (0f, "fanfare", 1f));

            Add("81_lose", 2.7f, Stage,
                t =>
                {
                    Frame(1f, t, 0f);
                    At(t, 0.05f, () => Act(1));
                },
                t => Caption(t, null, default, "...or get fired."), (0.1f, "womp", 1f));

            Add("82_end", 5.2f, Stage,
                t =>
                {
                    Transform stage = VictoryStage.Instance.transform;
                    Look(stage.TransformPoint(new Vector3(Mathf.Sin(t * 0.3f) * 0.2f, 2.1f, -8.1f + t * 0.08f)), stage.TransformPoint(new Vector3(0f, 1.42f, 0.7f)), 38f);
                    At(t, 0.05f, () => Act(2));
                    At(t, 3.0f, () => Act(3));
                },
                t =>
                {
                    float show = Ease(t, 0.8f, 0.5f);
                    ShadeTop(380f, 0.75f * show);
                    Logo(24f, 190, show);
                    if (t > 1.5f)
                    {
                        Caption(t - 1.5f, null, default, "Host a game, invite friends, or play with bots.");
                    }

                    MenuGui.Fill(new Rect(0f, 0f, MenuGui.Width, MenuGui.Height), new Color(0f, 0f, 0f, Ease(t, 4.6f, 0.55f)));
                });
        }
    }
}
#endif
