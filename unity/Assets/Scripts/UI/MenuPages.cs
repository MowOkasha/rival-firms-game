using System;
using System.Collections.Generic;
using UnityEngine;

namespace RivalFirms
{
    /// <summary>Pieces shared by the home screen and the in-game menu: sound settings, friends lists and invites.</summary>
    public static class MenuPages
    {
        private static float _friendOffset;
        private static string _copied = string.Empty;
        private static float _copiedUntil;

        public static void DrawSettings(Rect r)
        {
            OfficeAmbienceAndFoleyManager audio = OfficeAmbienceAndFoleyManager.EnsureInstance();
            GameMusicManager music = GameMusicManager.EnsureInstance();
            float y = r.y;
            float master = SliderRow(r, ref y, "Main volume", audio.MasterVolume);
            float musicVolume = SliderRow(r, ref y, "Music", music.MusicVolume);
            float effects = SliderRow(r, ref y, "Sound effects", audio.SfxVolume);
            float ambience = SliderRow(r, ref y, "Office noise", audio.AmbienceVolume);
            if (!Mathf.Approximately(master, audio.MasterVolume)
                || !Mathf.Approximately(effects, audio.SfxVolume)
                || !Mathf.Approximately(ambience, audio.AmbienceVolume))
            {
                audio.SetVolumes(master, effects, ambience);
            }

            if (!Mathf.Approximately(musicVolume, music.MusicVolume))
            {
                music.SetMusicVolume(musicVolume);
            }

            float span = DisplaySettings.WidestView - DisplaySettings.NarrowestView;
            float view = (DisplaySettings.FieldOfView - DisplaySettings.NarrowestView) / span;
            float nextView = SliderRow(r, ref y, "Field of view", view, $"{DisplaySettings.FieldOfView:0}°");
            if (!Mathf.Approximately(view, nextView))
            {
                DisplaySettings.FieldOfView = DisplaySettings.NarrowestView + nextView * span;
            }

            y += 10f;
            bool full = Screen.fullScreen;
            if (ToggleRow(r, ref y, "Full screen", full) != full)
            {
                SetFullScreen(!full);
            }

            bool vsync = DisplaySettings.VSync;
            if (ToggleRow(r, ref y, "Smooth motion (VSync)", vsync) != vsync)
            {
                DisplaySettings.VSync = !vsync;
            }

            if (DevMode.Available)
            {
                bool dev = DevMode.Enabled;
                bool next = ToggleRow(r, ref y, "Dev mode (testing tools)", dev);
                if (next != dev)
                {
                    DevMode.Enabled = next;
                }
            }
        }

        private static void SetFullScreen(bool on)
        {
            if (on)
            {
                Resolution native = Screen.currentResolution;
                Screen.SetResolution(native.width, native.height, FullScreenMode.FullScreenWindow);
            }
            else
            {
                Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
            }
        }

        private static float SliderRow(Rect r, ref float y, string label, float value, string shown = null)
        {
            MenuGui.Text(new Rect(r.x, y, 260f, 52f), label, 24, MenuGui.Ink, anchor: TextAnchor.MiddleLeft);
            float next = MenuGui.Slider(new Rect(r.x + 270f, y, r.width - 370f, 52f), value);
            MenuGui.Text(new Rect(r.xMax - 80f, y, 80f, 52f), shown ?? $"{Mathf.RoundToInt(next * 100f)}%", 22, MenuGui.InkSoft, anchor: TextAnchor.MiddleRight);
            y += 58f;
            return next;
        }

        private static bool ToggleRow(Rect r, ref float y, string label, bool value)
        {
            MenuGui.Text(new Rect(r.x, y, r.width - 100f, 52f), label, 24, MenuGui.Ink, anchor: TextAnchor.MiddleLeft);
            bool next = MenuGui.Toggle(new Rect(r.xMax - 72f, y + 8f, 72f, 36f), value);
            y += 58f;
            return next;
        }

        /// <summary>Copies text and shows "Copied" on that button for a moment.</summary>
        public static void CopyButton(Rect r, string label, string text, MenuGui.ButtonKind kind = MenuGui.ButtonKind.Secondary, int size = 21)
        {
            bool justCopied = _copied == label && Time.unscaledTime < _copiedUntil;
            if (MenuGui.Button(r, justCopied ? "Copied" : label, kind, size))
            {
                GUIUtility.systemCopyBuffer = text;
                _copied = label;
                _copiedUntil = Time.unscaledTime + 1.8f;
            }
        }

        /// <summary>
        /// Steam friends with one button each: Invite when we are in an office, Join when they are in one.
        /// </summary>
        public static void DrawFriends(Rect r, SteamLobby steam, bool inviting)
        {
            steam.RefreshFriends();
            IReadOnlyList<SteamLobby.Friend> friends = steam.Friends;
            MenuGui.Fill(r, MenuGui.Hex(0xE9E1CE), 6f);
            if (friends.Count == 0)
            {
                MenuGui.Text(new Rect(r.x + 30f, r.y, r.width - 60f, r.height), "None of your Steam friends are online right now.", 22, MenuGui.InkSoft, anchor: TextAnchor.MiddleCenter, wrap: true);
                return;
            }

            const float row = 68f;
            float overflow = Mathf.Max(0f, friends.Count * row + 12f - r.height);
            if (Event.current.type == EventType.ScrollWheel && MenuGui.IsHovered(r))
            {
                _friendOffset += Event.current.delta.y * 18f;
                Event.current.Use();
            }

            _friendOffset = Mathf.Clamp(_friendOffset, 0f, overflow);
            for (int i = 0; i < friends.Count; i++)
            {
                float y = r.y + 6f + i * row - _friendOffset;
                float hidden = Mathf.Max(r.y - y, y + row - r.yMax);
                if (hidden > row * 0.35f)
                {
                    continue; // mostly outside the list
                }

                DrawFriendRow(new Rect(r.x + 10f, y, r.width - (overflow > 0f ? 34f : 20f), row - 6f), steam, friends[i], inviting);
            }

            if (overflow > 0f)
            {
                float thumb = Mathf.Max(40f, r.height * r.height / (r.height + overflow));
                MenuGui.Fill(new Rect(r.xMax - 14f, r.y + 6f, 6f, r.height - 12f), MenuGui.Hex(0xD3C9AF), 3f);
                MenuGui.Fill(new Rect(r.xMax - 14f, r.y + 6f + (r.height - 12f - thumb) * (_friendOffset / overflow), 6f, thumb), MenuGui.InkSoft, 3f);
            }
        }

        private static void DrawFriendRow(Rect r, SteamLobby steam, SteamLobby.Friend friend, bool inviting)
        {
            MenuGui.Fill(r, MenuGui.Paper, 6f);
            Rect picture = new Rect(r.x + 8f, r.y + 8f, r.height - 16f, r.height - 16f);
            if (friend.Avatar != null)
            {
                MenuGui.Picture(picture, friend.Avatar, 4f);
            }
            else
            {
                MenuGui.Fill(picture, MenuGui.Navy, 4f);
                MenuGui.Text(picture, friend.Name.Length > 0 ? friend.Name.Substring(0, 1).ToUpperInvariant() : "?", 24, MenuGui.Cream, MenuGui.Face.Display, TextAnchor.MiddleCenter);
            }

            string status = friend.Status switch
            {
                SteamLobby.FriendStatus.InOffice => "In an office",
                SteamLobby.FriendStatus.InMenu => DevMode.Available ? "Has the test game open" : "In the menu",
                _ => "Online"
            };
            Color dot = friend.Status == SteamLobby.FriendStatus.Online ? MenuGui.Hex(0x4C8FC7) : MenuGui.Green;
            float textX = picture.xMax + 14f;
            string name = friend.Name.Length > 22 ? friend.Name.Substring(0, 21) + "…" : friend.Name;
            MenuGui.Text(new Rect(textX, r.y + 6f, r.width - 260f, 28f), name, 22, MenuGui.Ink, anchor: TextAnchor.MiddleLeft);
            MenuGui.Fill(new Rect(textX, r.y + 41f, 9f, 9f), dot, 4.5f);
            MenuGui.Text(new Rect(textX + 16f, r.y + 33f, r.width - 260f, 25f), status, 17, MenuGui.InkSoft, anchor: TextAnchor.MiddleLeft);

            Rect button = new Rect(r.xMax - 128f, r.y + 9f, 118f, r.height - 18f);
            bool before = GUI.enabled;
            if (inviting)
            {
                bool sent = steam.WasJustInvited(friend.Id);
                GUI.enabled = before && !sent;
                if (MenuGui.Button(button, sent ? "Sent" : "Invite", MenuGui.ButtonKind.Primary, 20))
                {
                    steam.InviteFriend(friend.Id);
                }
            }
            else if (friend.Status == SteamLobby.FriendStatus.InOffice)
            {
                GUI.enabled = before && !steam.IsBusy;
                if (MenuGui.Button(button, "Join", MenuGui.ButtonKind.Primary, 20))
                {
                    steam.JoinLobby(friend.LobbyId);
                }
            }

            GUI.enabled = before;
        }

        /// <summary>Card shown on top of any screen when a friend sends an invite.</summary>
        public static void DrawInviteCard(SteamLobby steam)
        {
            if (steam == null || steam.PendingInviteLobby == 0UL)
            {
                return;
            }

            Rect r = new Rect(MenuGui.Width - 500f, 120f, 460f, 190f);
            MenuGui.Fill(new Rect(r.x + 6f, r.y + 8f, r.width, r.height), new Color(0f, 0f, 0f, 0.4f), 8f);
            MenuGui.Fill(r, MenuGui.Paper, 8f);
            MenuGui.Fill(new Rect(r.x, r.y + 10f, 8f, r.height - 20f), MenuGui.Gold);
            MenuGui.Text(new Rect(r.x + 28f, r.y + 14f, r.width - 50f, 40f), "YOU'RE INVITED", 32, MenuGui.Navy, MenuGui.Face.Display, TextAnchor.MiddleLeft);
            MenuGui.Text(new Rect(r.x + 28f, r.y + 56f, r.width - 50f, 50f), $"{steam.PendingInviteName} wants you in their office.", 21, MenuGui.Ink, anchor: TextAnchor.UpperLeft, wrap: true);
            if (MenuGui.Button(new Rect(r.x + 28f, r.y + 122f, 250f, 50f), "Join", MenuGui.ButtonKind.Primary, 22))
            {
                steam.AcceptInvite();
            }
            else if (MenuGui.Button(new Rect(r.x + 290f, r.y + 122f, 145f, 50f), "Not now", MenuGui.ButtonKind.Secondary, 20))
            {
                steam.DeclineInvite();
            }
        }

        /// <summary>First address of this computer on the home network, for friends in the same house.</summary>
        public static string LocalAddress()
        {
            if (_localAddress != null)
            {
                return _localAddress;
            }

            _localAddress = "not found";
            try
            {
                foreach (System.Net.NetworkInformation.NetworkInterface card in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (card.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up)
                    {
                        continue;
                    }

                    foreach (System.Net.NetworkInformation.UnicastIPAddressInformation info in card.GetIPProperties().UnicastAddresses)
                    {
                        string address = info.Address.ToString();
                        if (info.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork
                            && (address.StartsWith("192.168.", StringComparison.Ordinal) || address.StartsWith("10.", StringComparison.Ordinal) || address.StartsWith("172.", StringComparison.Ordinal)))
                        {
                            _localAddress = address;
                            return _localAddress;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[MenuPages] Could not read the local network address: {e.Message}");
            }

            return _localAddress;
        }

        private static string _localAddress;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _friendOffset = 0f;
            _copied = string.Empty;
            _copiedUntil = 0f;
            _localAddress = null;
        }
    }
}
