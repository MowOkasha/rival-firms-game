#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mirror;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace RivalFirms.Film
{
    /// <summary>
    /// Films the "How to play" intro inside the real game: bots are the actors, the offices are the set, and every
    /// frame is saved as a picture. Editor only. tools/film/make_intro.sh runs it and turns the pictures into the
    /// video, so the intro can be filmed again whenever the game changes.
    /// </summary>
    public partial class IntroFilm : MonoBehaviour
    {
        private const int Fps = 30;

        private sealed class Shot
        {
            public string Name;
            public float Seconds;

            /// <summary>Places everyone. Runs before the first frame.</summary>
            public Func<IEnumerator> Prepare;

            /// <summary>Called before every frame with the seconds since the start.</summary>
            public Action<float> Frame;

            /// <summary>Drawn on top of every frame.</summary>
            public Action<float> Draw;
            public (float at, string clip, float volume)[] Sounds = Array.Empty<(float, string, float)>();

            /// <summary>Filmed through a player's own eyes instead of the film camera.</summary>
            public bool ThroughEyes;
        }

        public static string Progress { get; private set; } = "idle";

        private readonly List<Shot> _shots = new List<Shot>();
        private Camera _lens;
        private Shot _now;
        private float _t;
        private string _folder;

        /// <param name="only">Comma separated shot names, or empty for all.</param>
        /// <param name="stills">Just a few pictures of each shot, to check it.</param>
        public static void Begin(string folder, string only, bool stills)
        {
            Progress = "starting";
            IntroFilm film = new GameObject("IntroFilm").AddComponent<IntroFilm>();
            film._folder = folder;
            film.StartCoroutine(film.Run(only, stills));
        }

        private IEnumerator Run(string only, bool stills)
        {
            Directory.CreateDirectory(_folder);
            BuildShots();
            string[] wanted = only.Split(',', StringSplitOptions.RemoveEmptyEntries);
            Shot[] list = _shots.Where(s => wanted.Length == 0 || wanted.Contains(s.Name)).ToArray();
            yield return Cast();

            _lens = new GameObject("FilmCamera").AddComponent<Camera>();
            _lens.depth = 50f;
            _lens.nearClipPlane = 0.05f;
            _lens.farClipPlane = 120f;
            _lens.gameObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            WriteSheet();

            foreach (Shot shot in list)
            {
                Progress = "filming " + shot.Name;
                Time.captureFramerate = 0;
                ClearSet();
                _now = null;
                UseFilmCamera(!shot.ThroughEyes);
                if (shot.Prepare != null)
                {
                    yield return shot.Prepare();
                }

                _now = shot;
                for (int i = 0; i < 20; i++)
                {
                    // Lets everyone settle on their marks before the camera rolls.
                    shot.Frame?.Invoke(0f);
                    yield return null;
                }

                string folder = Path.Combine(_folder, shot.Name);
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, true);
                }

                Directory.CreateDirectory(folder);
                Time.captureFramerate = Fps;
                int frames = Mathf.RoundToInt(shot.Seconds * Fps);
                for (int i = 0; i < frames; i++)
                {
                    yield return null;
                    _t = i / (float)Fps;
                    shot.Frame?.Invoke(_t);
                    yield return new WaitForEndOfFrame();
                    bool keep = !stills || i == frames * 15 / 100 || i == frames * 50 / 100 || i == frames * 88 / 100;
                    if (!keep)
                    {
                        continue;
                    }

                    Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(folder, $"{i:0000}.jpg"), picture.EncodeToJPG(stills ? 80 : 96));
                    Destroy(picture);
                }

                Time.captureFramerate = 0;
            }

            // Some sounds are only made the first time the game needs them, so they are collected last.
            SaveSounds();
            _now = null;
            NetworkedPlayerController.FilmCamera = null;
            Destroy(_lens.gameObject);
            Progress = "done";
            Destroy(gameObject);
        }

        /// <summary>Shot order, lengths and sounds, for the script that puts the video together.</summary>
        private void WriteSheet()
        {
            List<string> lines = new List<string>();
            foreach (Shot shot in _shots)
            {
                lines.Add($"shot\t{shot.Name}\t{shot.Seconds.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
                foreach ((float at, string clip, float volume) in shot.Sounds)
                {
                    lines.Add(FormattableString.Invariant($"sound\t{at}\t{clip}\t{volume}"));
                }
            }

            File.WriteAllLines(Path.Combine(_folder, "sheet.tsv"), lines);
        }

        // ------------------------------------------------------------------
        // Actors
        // ------------------------------------------------------------------

        private NetworkedPlayerController _jkBoss, _jkAnalyst, _jkTrader, _jkIt, _jkIntern, _jkExtra;
        private NetworkedPlayerController _csBoss, _csAnalyst, _csTrader, _csIt, _csIntern, _csExtra;
        private NetworkedPlayerController[] _everyone;

        private IEnumerator Cast()
        {
            BotManager.TeamSize = 6;
            MatchLoopManager match = MatchLoopManager.Instance;
            match.ServerStartMatch();
            yield return new WaitForSeconds(0.6f);
            foreach (SplashAndTitleScreenUI title in FindObjectsByType<SplashAndTitleScreenUI>())
            {
                title.enabled = false;
            }

            HideHud<MatchHud>();
            HideHud<InventoryHud>();
            HideHud<MeetingAndTasksHud>();
            HideHud<ConnectionHud>();
            HideHud<ControlsCheatSheetUI>();
            HideHud<VictoryHud>();
            HideHud<DayEventHud>();
            HideHud<Voice.VivoxProximityVoiceManager>();

            // It would hand the jobs out again.
            BotManager.Instance.enabled = false;
            NetworkedPlayerController me = NetworkedPlayerController.LocalPlayer;
            Queue<NetworkedPlayerController> jk = new Queue<NetworkedPlayerController>(Team(FirmId.FirmA).Where(p => p != me));
            Queue<NetworkedPlayerController> cs = new Queue<NetworkedPlayerController>(Team(FirmId.FirmB));
            _jkBoss = me;
            _jkAnalyst = jk.Dequeue();
            _jkTrader = jk.Dequeue();
            _jkIt = jk.Dequeue();
            _jkIntern = jk.Dequeue();
            _jkExtra = jk.Dequeue();
            _csBoss = cs.Dequeue();
            _csAnalyst = cs.Dequeue();
            _csTrader = cs.Dequeue();
            _csIt = cs.Dequeue();
            _csIntern = cs.Dequeue();
            _csExtra = cs.Dequeue();
            _everyone = new[]
            {
                _jkBoss, _jkAnalyst, _jkTrader, _jkIt, _jkIntern, _jkExtra, _csBoss, _csAnalyst, _csTrader, _csIt, _csIntern, _csExtra
            };
        }

        /// <summary>Names, jobs and loyalties. A new match shuffles them, so this runs before every shot.</summary>
        private void DressCast()
        {
            Play(_jkBoss, "Richard", FirmRole.Boss);
            Play(_jkAnalyst, "Evelyn", FirmRole.Analyst);
            Play(_jkTrader, "Nina", FirmRole.Analyst);
            Play(_jkIt, "Marcus", FirmRole.ITHacker);
            Play(_jkIntern, "Kyle", FirmRole.Intern);
            Play(_jkExtra, "Theo", FirmRole.Analyst);
            Play(_csBoss, "Victoria", FirmRole.Boss);
            Play(_csAnalyst, "Brad", FirmRole.Analyst);
            Play(_csTrader, "Greta", FirmRole.Analyst);
            Play(_csIt, "Otto", FirmRole.ITHacker);
            Play(_csIntern, "Poppy", FirmRole.Intern);
            Play(_csExtra, "Hugo", FirmRole.Analyst);
            foreach (NetworkedPlayerController actor in _everyone)
            {
                SecretRoleManager.Instance.ServerSetPlayerAllegiance(actor, false, false, actor.firmId, false);
            }
        }

        private static IEnumerable<NetworkedPlayerController> Team(FirmId firm)
        {
            return BotManager.Everyone.Where(p => p != null && p.firmId == firm).ToArray();
        }

        private static void Play(NetworkedPlayerController actor, string name, FirmRole role)
        {
            actor.displayName = name;
            actor.role = role;
        }

        private static void HideHud<T>() where T : MonoBehaviour
        {
            foreach (T hud in FindObjectsByType<T>())
            {
                hud.enabled = false;
            }
        }

        // ------------------------------------------------------------------
        // Set
        // ------------------------------------------------------------------

        private readonly List<GameObject> _props = new List<GameObject>();

        private void ClearSet()
        {
            MatchLoopManager match = MatchLoopManager.Instance;
            if (match.currentPhase != MatchPhase.Workday)
            {
                match.ServerStartMatch();
            }

            match.phaseTimeRemaining = 273f;
            SetEvent(DayEvent.None);
            HoldPrices();
            foreach (GameObject prop in _props)
            {
                Destroy(prop);
            }

            _props.Clear();
            CutPower(true, false);
            CutPower(false, false);

            foreach (BreakroomFireInteractable fire in FindObjectsByType<BreakroomFireInteractable>())
            {
                fire.isOnFire = false;
            }

            foreach (OfficeDoor door in FindObjectsByType<OfficeDoor>())
            {
                door.isOpen = false;
            }

            foreach (DeskTerminalInteractable desk in DeskTerminalInteractable.All)
            {
                desk.trouble = DeskTrouble.None;
            }

            foreach (BinInteractable bin in BinInteractable.All)
            {
                bin.isOnFire = false;
            }

            ToolShelfItem.ServerRestockAll();
            foreach (WorldNameTag tag in FindObjectsByType<WorldNameTag>())
            {
                tag.gameObject.SetActive(false);
            }

            foreach (AmbientOfficeNpc npc in FindObjectsByType<AmbientOfficeNpc>())
            {
                // Passers-by walk through the shots otherwise.
                npc.gameObject.SetActive(false);
            }

            DressCast();
            _jkBoss.LeaveSeatAtOnce();
            if (BurnerPhoneUI.Instance.IsOpen)
            {
                BurnerPhoneUI.Instance.Close(false);
            }

            NetworkedPlayerController.IsAnyUiModalOpen = false;
            for (int i = 0; i < _everyone.Length; i++)
            {
                NetworkedPlayerController actor = _everyone[i];
                Control(actor, false);
                actor.matchResult = MatchResult.None;
                actor.GetComponent<BonkIdentityController>().ServerResetBonkState();
                actor.GetComponent<PlayerInventory>().ServerResetInventoryForNewMatch();
                actor.GetComponent<HandEmoteController>().ServerPerformEmote(HandEmoteType.None);
                foreach (SpeechBubble bubble in actor.GetComponentsInChildren<SpeechBubble>())
                {
                    bubble.gameObject.SetActive(false);
                }

                Put(actor, new Vector3(i * 2f, -90f, 0f), 0f);
            }
        }

        private const System.Reflection.BindingFlags Inside = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;

        /// <summary>The film picks the day's event itself.</summary>
        private static void SetEvent(DayEvent today)
        {
            typeof(DayEventManager).GetField("_today", Inside).SetValue(DayEventManager.Instance, today);
            typeof(DayEventManager).GetField("_next", Inside).SetValue(DayEventManager.Instance, float.MaxValue);
            typeof(DayEventManager).GetField("_alarmEnds", Inside).SetValue(DayEventManager.Instance, 0d);
        }

        /// <summary>Stops the real market, so the chart does what the script says.</summary>
        private static void HoldPrices()
        {
            typeof(MarketManager).GetField("_priceTimer", Inside).SetValue(MarketManager.Instance, 9999f);
            typeof(MarketManager).GetField("_nextEventTimer", Inside).SetValue(MarketManager.Instance, 9999f);
        }

        private static void Price(int stock, float price)
        {
            StockState state = MarketManager.Instance.Stocks[stock];
            state.currentPrice = price;
            MarketManager.Instance.Stocks[stock] = state;
        }

        /// <summary>A few minutes of history for every chart, ending at today's prices.</summary>
        private static void DrawHistory(int main, Func<float, float> shape)
        {
            MarketManager market = MarketManager.Instance;
            var charts = (List<List<Candle>>)typeof(MarketManager).GetField("_charts", Inside).GetValue(market);
            charts.Clear();
            for (int stock = 0; stock < market.Stocks.Count; stock++)
            {
                float based = market.Stocks[stock].basePrice;
                float At(int i) => stock == main ? shape(i / 30f) : based * (1f + 0.07f * Mathf.Sin(i * 0.5f + stock * 2f) + 0.03f * Mathf.Sin(i * 1.3f + stock));
                List<Candle> chart = new List<Candle>();
                for (int i = 0; i < 30; i++)
                {
                    float open = At(i);
                    float close = At(i + 1);
                    float wick = based * (0.006f + 0.012f * Mathf.Abs(Mathf.Sin(i * 2.7f + stock)));
                    chart.Add(new Candle { open = open, close = close, high = Mathf.Max(open, close) + wick, low = Mathf.Min(open, close) - wick });
                }

                charts.Add(chart);
                Price(stock, At(30));
            }

            SetCandleEnd(9999f);
        }

        private static void SetCandleEnd(float at) => typeof(MarketManager).GetField("_candleEnds", Inside).SetValue(MarketManager.Instance, at);

        private static void CutPower(bool jk, bool cut)
        {
            ((BreakerPanelInteractable)Station("BreakerPanel_Cabinet", jk)).isPowerCut = cut;
            if (jk)
            {
                FirmSystemsManager.Instance.firmAPowerCut = cut;
            }
            else
            {
                FirmSystemsManager.Instance.firmBPowerCut = cut;
            }
        }

        /// <summary>False hands the character to the director, true gives it back its own legs (but never its mind).</summary>
        private static void Control(NetworkedPlayerController actor, bool itself)
        {
            if (actor.TryGetComponent(out BotBrain brain))
            {
                brain.enabled = false;
                brain.Body.enabled = itself;
            }

            actor.GetComponent<CharacterController>().enabled = itself;
        }

        /// <summary>Lets slaps, bonks and mugs hit somebody the director is holding in place.</summary>
        private static void Solid(NetworkedPlayerController actor)
        {
            actor.GetComponent<CharacterController>().enabled = true;
        }

        private static void Put(NetworkedPlayerController actor, Vector3 at, float yaw)
        {
            actor.isSeatedAtDesk = false;
            actor.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            Physics.SyncTransforms();
        }

        private static void Seat(NetworkedPlayerController actor, string desk, bool jk)
        {
            Transform seat = BotNav.SeatOf(Station(desk, jk));
            actor.transform.SetPositionAndRotation(new Vector3(seat.position.x, 0.08f, seat.position.z), Quaternion.Euler(0f, seat.eulerAngles.y, 0f));
            actor.isSeatedAtDesk = true;
        }

        private static Component Station(string name, bool jk)
        {
            return FindObjectsByType<MonoBehaviour>().First(m => m is IInteractable && m.name.StartsWith(name, StringComparison.Ordinal) && m.transform.position.x < 0f == jk);
        }

        /// <summary>Walks in a straight line, turning to face the way it goes.</summary>
        private static void Walk(NetworkedPlayerController actor, Vector3 from, Vector3 to, float along)
        {
            along = Mathf.Clamp01(along);
            Vector3 way = to - from;
            actor.isSeatedAtDesk = false;
            actor.transform.SetPositionAndRotation(Vector3.Lerp(from, to, along), Quaternion.Euler(0f, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, 0f));
            Physics.SyncTransforms();
        }

        private static void Face(NetworkedPlayerController actor, Vector3 point)
        {
            Vector3 way = point - actor.transform.position;
            actor.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, 0f);
            Physics.SyncTransforms();
        }

        private static void Hold(NetworkedPlayerController actor, ItemType item)
        {
            actor.GetComponent<PlayerInventory>().visibleHandItem = item;
        }

        private static void Sign(NetworkedPlayerController actor, HandEmoteType sign)
        {
            actor.GetComponent<HandEmoteController>().ServerPerformEmote(sign);
        }

        private static void Say(NetworkedPlayerController actor, string line)
        {
            actor.GetComponent<PlayerSpeech>().ServerSay(line);
        }

        private readonly HashSet<string> _did = new HashSet<string>();

        /// <summary>Runs something once, the first time the clock passes a moment.</summary>
        private void At(float t, float moment, Action what)
        {
            if (t < 0.02f)
            {
                _did.Clear();
            }

            if (t >= moment && _did.Add(_now.Name + moment.ToString("F2")))
            {
                what();
            }
        }

        // ------------------------------------------------------------------
        // Camera
        // ------------------------------------------------------------------

        private void UseFilmCamera(bool use)
        {
            NetworkedPlayerController me = NetworkedPlayerController.LocalPlayer;
            _lens.enabled = use;
            NetworkedPlayerController.FilmCamera = use ? _lens : null;
            me.WatchFromStage(use);
            me.enabled = !use;
            me.SetCursorLocked(false);
        }

        private void Look(Vector3 from, Vector3 at, float fov)
        {
            _lens.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
            _lens.fieldOfView = fov;
        }

        private MonitorScreen _screen;

        /// <summary>Starts on the whole monitor and moves in on part of it. Places are 0 to 1 from the bottom left.</summary>
        private void LookAtMonitor(float t, Vector2 at, float zoom)
        {
            _lens.enabled = true;
            _screen = (MonitorScreen)typeof(NetworkedPlayerController)
                .GetField("_seatScreen", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(_jkBoss);
            _lens.fieldOfView = 40f;
            _screen.GetViewPose(40f, 16f / 9f, out Vector3 from, out Quaternion turn);
            float along = Ease(t, 0.1f, _now.Seconds * 0.6f);
            Vector3 target = OnGlass(Vector2.Lerp(new Vector2(0.5f, 0.5f), at, along * (1f - 1f / zoom) * 1.6f));
            float distance = Vector3.Distance(from, _screen.mainScreen.transform.position) * Mathf.Lerp(1f, 1f / zoom, along);
            _lens.transform.SetPositionAndRotation(target - turn * Vector3.forward * distance, turn);
        }

        private Vector3 OnGlass(Vector2 at)
        {
            Transform glass = _screen.mainScreen.transform;
            Vector2 size = _screen.WorldSize;
            return glass.position + glass.right * ((at.x - 0.5f) * size.x) + glass.up * ((at.y - 0.5f) * size.y);
        }

        private void Glide(float t, Vector3 from, Vector3 to, Vector3 atFrom, Vector3 atTo, float fov)
        {
            float along = Mathf.Clamp01(t / _now.Seconds);
            Look(Vector3.Lerp(from, to, along), Vector3.Lerp(atFrom, atTo, along), fov);
        }

        // ------------------------------------------------------------------
        // Lettering
        // ------------------------------------------------------------------

        private void OnGUI()
        {
            if (_now?.Draw == null)
            {
                return;
            }

            GUI.depth = -2000;
            MenuGui.Begin();
            _now.Draw(_t);
        }

        private static float Ease(float t, float from, float seconds)
        {
            return Mathf.SmoothStep(0f, 1f, (t - from) / seconds);
        }

        private static Color Fade(Color color, float alpha) => new Color(color.r, color.g, color.b, color.a * alpha);

        /// <summary>One line at the bottom, with who it is about in a coloured tab.</summary>
        private static void Caption(float t, string who, Color tab, string line, bool top = false)
        {
            float show = Ease(t, 0f, 0.22f);
            float y = top ? 16f - (1f - show) * 40f : MenuGui.Height - 176f + (1f - show) * 40f;
            float textWidth = MenuGui.TextWidth(line, 62, MenuGui.Face.Display);
            float tabWidth = string.IsNullOrEmpty(who) ? 0f : MenuGui.TextWidth(who, 44, MenuGui.Face.Display) + 56f;
            float width = tabWidth + textWidth + 84f;
            float x = (MenuGui.Width - width) * 0.5f;
            MenuGui.Fill(new Rect(x, y, width, 98f), new Color(0.07f, 0.07f, 0.08f, 0.90f * show), 10f);
            if (tabWidth > 0f)
            {
                MenuGui.Fill(new Rect(x, y, tabWidth, 98f), Fade(tab, show), 10f);
                MenuGui.Text(new Rect(x, y + 3f, tabWidth, 98f), who, 44, Fade(MenuGui.Cream, show), MenuGui.Face.Display, TextAnchor.MiddleCenter);
            }

            MenuGui.Text(new Rect(x + tabWidth + 42f, y + 3f, textWidth + 20f, 98f), line, 62, Fade(MenuGui.Cream, show), MenuGui.Face.Display, TextAnchor.MiddleLeft);
        }

        /// <summary>A mouse pointer gliding between places on a 1920 x 1080 screen, with a ring when it clicks.</summary>
        private void PointerOnGlass(float t, params (float at, float x, float y, bool click)[] stops)
        {
            for (int i = 0; i < stops.Length && _screen != null; i++)
            {
                Vector3 seen = _lens.WorldToScreenPoint(OnGlass(new Vector2(stops[i].x, stops[i].y)));
                stops[i].x = seen.x * MenuGui.Width / Screen.width;
                stops[i].y = (Screen.height - seen.y) * MenuGui.Height / Screen.height;
            }

            Pointer(t, stops);
        }

        private static void Pointer(float t, params (float at, float x, float y, bool click)[] stops)
        {
            Vector2 at = new Vector2(stops[0].x, stops[0].y);
            float ring = 0f;
            for (int i = 0; i < stops.Length; i++)
            {
                if (i > 0)
                {
                    at = Vector2.Lerp(at, new Vector2(stops[i].x, stops[i].y), Ease(t, stops[i].at - 0.45f, 0.42f));
                }

                if (stops[i].click && t >= stops[i].at && t < stops[i].at + 0.35f)
                {
                    ring = (t - stops[i].at) / 0.35f;
                }
            }

            if (ring > 0f)
            {
                float size = 30f + ring * 70f;
                MenuGui.Outline(new Rect(at.x - size * 0.5f, at.y - size * 0.5f, size, size), new Color(0.94f, 0.72f, 0.24f, 1f - ring), 6f, size * 0.5f);
            }

            GUI.DrawTexture(MenuGui.Px(new Rect(at.x, at.y, 44f, 60f)), Arrow);
        }

        private static Texture2D _arrow;

        private static Texture2D Arrow
        {
            get
            {
                if (_arrow != null)
                {
                    return _arrow;
                }

                Vector2[] outline = { new Vector2(0, 0), new Vector2(0, 50), new Vector2(11, 40), new Vector2(19, 58), new Vector2(28, 54), new Vector2(20, 37), new Vector2(36, 36) };
                _arrow = new Texture2D(44, 60, TextureFormat.RGBA32, false);
                for (int y = 0; y < 60; y++)
                {
                    for (int x = 0; x < 44; x++)
                    {
                        Vector2 p = new Vector2(x - 2f, y - 1f);
                        bool inside = false;
                        float edge = 99f;
                        for (int i = 0, j = outline.Length - 1; i < outline.Length; j = i++)
                        {
                            Vector2 a = outline[i], b = outline[j];
                            if (a.y > p.y != b.y > p.y && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x)
                            {
                                inside = !inside;
                            }

                            float along = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude);
                            edge = Mathf.Min(edge, Vector2.Distance(p, a + (b - a) * along));
                        }

                        Color color = !inside ? new Color(0f, 0f, 0f, Mathf.Clamp01(1.6f - edge)) : edge < 2.4f ? Color.black : Color.white;
                        _arrow.SetPixel(x, 59 - y, color);
                    }
                }

                _arrow.Apply();
                return _arrow;
            }
        }

        // ------------------------------------------------------------------
        // Sounds, all taken from the game
        // ------------------------------------------------------------------

        private void SaveSounds()
        {
            string folder = Path.Combine(_folder, "sounds");
            Directory.CreateDirectory(folder);
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static
                | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
            GameplaySfxManager sfx = GameplaySfxManager.Instance;
            sfx.PlayResultLocal(true);
            sfx.PlayResultLocal(false);
            List<MonoBehaviour> owners = new List<MonoBehaviour> { sfx, _jkBoss.GetComponent<SlapController>(), _jkBoss.GetComponent<BonkIdentityController>(), _jkBoss.GetComponent<EvidenceCameraController>() };
            owners.AddRange(FindObjectsByType<MonoBehaviour>().Where(m => m.GetType().Name is "GameMusicManager" or "OfficeAmbienceAndFoleyManager"));
            foreach (MonoBehaviour owner in owners)
            {
                foreach (System.Reflection.FieldInfo field in owner.GetType().GetFields(any))
                {
                    if (field.FieldType == typeof(AudioClip) && field.GetValue(owner) is AudioClip clip && clip != null)
                    {
                        SaveWave(Path.Combine(folder, field.Name.TrimStart('_') + ".wav"), clip);
                    }
                }
            }
        }

        private static void SaveWave(string path, AudioClip clip)
        {
            float[] data = new float[clip.samples * clip.channels];
            clip.GetData(data, 0);
            using BinaryWriter writer = new BinaryWriter(File.Create(path));
            writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + data.Length * 2);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)clip.channels);
            writer.Write(clip.frequency);
            writer.Write(clip.frequency * clip.channels * 2);
            writer.Write((short)(clip.channels * 2));
            writer.Write((short)16);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            writer.Write(data.Length * 2);
            foreach (float sample in data)
            {
                writer.Write((short)(Mathf.Clamp(sample, -1f, 1f) * 32767f));
            }
        }
    }
}
#endif
