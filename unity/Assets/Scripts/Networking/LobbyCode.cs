using System.Text;

namespace RivalFirms
{
    /// <summary>
    /// Turns a long Steam lobby number into a short code people can read out loud, and back.
    /// Steam lobby numbers all share the same first half, so only the second half is needed.
    /// </summary>
    public static class LobbyCode
    {
        // No I, L, O or U: they get mixed up with 1, 0 and V.
        private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
        private const ulong SteamLobbyPrefix = 0x0186000000000000UL;
        private const int CodeLength = 7;

        public static string Encode(ulong lobbyId)
        {
            if (lobbyId == 0UL)
            {
                return string.Empty;
            }

            if ((lobbyId & 0xFFFFFFFF00000000UL) != SteamLobbyPrefix)
            {
                return lobbyId.ToString();
            }

            uint value = (uint)lobbyId;
            char[] code = new char[CodeLength];
            for (int i = CodeLength - 1; i >= 0; i--)
            {
                code[i] = Alphabet[(int)(value & 31)];
                value >>= 5;
            }

            string text = new string(code);
            return text.Substring(0, 3) + "-" + text.Substring(3);
        }

        /// <summary>Accepts a short code or a full lobby number. Dashes, spaces and lower case are fine.</summary>
        public static bool TryDecode(string text, out ulong lobbyId)
        {
            lobbyId = 0UL;
            StringBuilder clean = new StringBuilder();
            foreach (char raw in text ?? string.Empty)
            {
                if (char.IsLetterOrDigit(raw))
                {
                    char c = char.ToUpperInvariant(raw);
                    clean.Append(c == 'O' ? '0' : c == 'I' || c == 'L' ? '1' : c == 'U' ? 'V' : c);
                }
            }

            string code = clean.ToString();
            if (code.Length != CodeLength)
            {
                return code.Length > 12 && ulong.TryParse(code, out lobbyId) && lobbyId != 0UL;
            }

            ulong value = 0UL;
            foreach (char c in code)
            {
                int digit = Alphabet.IndexOf(c);
                if (digit < 0)
                {
                    return false;
                }

                value = (value << 5) | (uint)digit;
            }

            if (value == 0UL || value > uint.MaxValue)
            {
                return false;
            }

            lobbyId = SteamLobbyPrefix | value;
            return true;
        }
    }
}
