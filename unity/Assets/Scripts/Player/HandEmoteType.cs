using UnityEngine;

namespace RivalFirms
{
    /// <summary>
    /// Networked 3D hand signs and comedic gestures (NYSE open-outcry trading floor signs + office emotes).
    /// </summary>
    public enum HandEmoteType
    {
        None = 0,
        NyseBuy = 1,
        NyseSell = 2,
        NyseHold = 3,
        NyseMoon = 4,
        ThumbsUp = 5,
        ThumbsDown = 6,
        Shhh = 7,
        MiddleFinger = 8,
        Point = 9,
        Cheer = 10,
        Clap = 11,
        Dance = 12,
        Cry = 13,
        Facepalm = 14
    }

    /// <summary>
    /// Display labels, category tags, world-space callouts, accent colors, and durations for each <see cref="HandEmoteType"/>.
    /// </summary>
    public static class HandEmoteMetadata
    {
        public static readonly HandEmoteType[] WheelOrder =
        {
            HandEmoteType.Point,
            HandEmoteType.NyseBuy,
            HandEmoteType.NyseSell,
            HandEmoteType.NyseHold,
            HandEmoteType.NyseMoon,
            HandEmoteType.ThumbsUp,
            HandEmoteType.ThumbsDown,
            HandEmoteType.Shhh,
            HandEmoteType.MiddleFinger,
            HandEmoteType.Cheer,
            HandEmoteType.Clap,
            HandEmoteType.Dance,
            HandEmoteType.Cry,
            HandEmoteType.Facepalm
        };

        /// <summary>Signs acted out with both arms and the whole body instead of one detailed hand.</summary>
        public static readonly HandEmoteType[] WholeBody =
        {
            HandEmoteType.Cheer, HandEmoteType.Clap, HandEmoteType.Dance, HandEmoteType.Cry, HandEmoteType.Facepalm
        };

        public static bool IsWholeBody(HandEmoteType emote) => emote >= HandEmoteType.Cheer && emote <= HandEmoteType.Facepalm;

        /// <summary>The face that goes with a sign, or null to leave it alone.</summary>
        public static Mood? FaceFor(HandEmoteType emote)
        {
            switch (emote)
            {
                case HandEmoteType.Cheer:
                case HandEmoteType.Clap:
                case HandEmoteType.Dance:
                case HandEmoteType.ThumbsUp:
                case HandEmoteType.NyseMoon:
                    return Mood.Happy;
                case HandEmoteType.Cry:
                case HandEmoteType.Facepalm:
                    return Mood.Sad;
                default:
                    return null;
            }
        }

        public static string GetDisplayName(HandEmoteType emote)
        {
            switch (emote)
            {
                case HandEmoteType.NyseBuy:      return "NYSE Buy";
                case HandEmoteType.NyseSell:     return "NYSE Sell";
                case HandEmoteType.NyseHold:     return "NYSE Hold";
                case HandEmoteType.NyseMoon:     return "To The Moon";
                case HandEmoteType.ThumbsUp:     return "Thumbs Up";
                case HandEmoteType.ThumbsDown:   return "Thumbs Down";
                case HandEmoteType.Shhh:         return "Shhh!";
                case HandEmoteType.MiddleFinger: return "The Bird";
                case HandEmoteType.Point:        return "Point";
                case HandEmoteType.Cheer:        return "Cheer";
                case HandEmoteType.Clap:         return "Clap";
                case HandEmoteType.Dance:        return "Dance";
                case HandEmoteType.Cry:          return "Cry";
                case HandEmoteType.Facepalm:     return "Facepalm";
                default:                         return "None";
            }
        }

        public static string GetShortTag(HandEmoteType emote)
        {
            switch (emote)
            {
                case HandEmoteType.NyseBuy:
                case HandEmoteType.NyseSell:
                case HandEmoteType.NyseHold:
                case HandEmoteType.NyseMoon:
                    return "NYSE";

                case HandEmoteType.ThumbsUp:
                case HandEmoteType.ThumbsDown:
                case HandEmoteType.Shhh:
                case HandEmoteType.MiddleFinger:
                    return "COMEDY";

                case HandEmoteType.Cheer:
                case HandEmoteType.Clap:
                case HandEmoteType.Dance:
                case HandEmoteType.Cry:
                case HandEmoteType.Facepalm:
                    return "MOOD";

                case HandEmoteType.Point:
                    return "BASIC";

                default:
                    return string.Empty;
            }
        }

        public static string GetCalloutText(HandEmoteType emote)
        {
            switch (emote)
            {
                case HandEmoteType.NyseBuy:      return "BUY! BUY! BUY!";
                case HandEmoteType.NyseSell:     return "SELL! DUMP IT!";
                case HandEmoteType.NyseHold:     return "HOLD / STOP";
                case HandEmoteType.NyseMoon:     return "TO THE MOON!";
                case HandEmoteType.ThumbsUp:     return "NICE CALL!";
                case HandEmoteType.ThumbsDown:   return "BOO!";
                case HandEmoteType.Shhh:         return "SHHH...";
                case HandEmoteType.MiddleFinger: return "[CENSORED]";
                case HandEmoteType.Cheer:        return "WOOOO!";
                default:                         return string.Empty;
            }
        }

        public static Color GetAccentColor(HandEmoteType emote)
        {
            switch (emote)
            {
                case HandEmoteType.NyseBuy:      return new Color(0.18f, 0.82f, 0.44f, 1f);
                case HandEmoteType.NyseSell:     return new Color(0.92f, 0.25f, 0.25f, 1f);
                case HandEmoteType.NyseHold:     return new Color(0.96f, 0.74f, 0.16f, 1f);
                case HandEmoteType.NyseMoon:     return new Color(0.22f, 0.78f, 0.98f, 1f);
                case HandEmoteType.ThumbsUp:     return new Color(0.36f, 0.88f, 0.45f, 1f);
                case HandEmoteType.ThumbsDown:   return new Color(0.94f, 0.42f, 0.22f, 1f);
                case HandEmoteType.Shhh:         return new Color(0.68f, 0.54f, 0.96f, 1f);
                case HandEmoteType.MiddleFinger: return new Color(0.96f, 0.22f, 0.46f, 1f);
                case HandEmoteType.Point:        return new Color(0.95f, 0.93f, 0.86f, 1f);
                case HandEmoteType.Cheer:        return new Color(0.98f, 0.78f, 0.22f, 1f);
                case HandEmoteType.Clap:         return new Color(0.98f, 0.66f, 0.32f, 1f);
                case HandEmoteType.Dance:        return new Color(0.93f, 0.46f, 0.82f, 1f);
                case HandEmoteType.Cry:          return new Color(0.48f, 0.72f, 0.95f, 1f);
                case HandEmoteType.Facepalm:     return new Color(0.70f, 0.70f, 0.74f, 1f);
                default:                         return Color.white;
            }
        }

        public static float GetDuration(HandEmoteType emote)
        {
            return emote == HandEmoteType.None ? 0f : emote == HandEmoteType.Dance ? 4.2f : IsWholeBody(emote) ? 3.2f : 2.6f;
        }
    }
}
