using System;
using Mirror;

namespace RivalFirms
{
    /// <summary>
    /// A connection with nobody at the other end. It lets a bot hold a seat exactly like a player, so pay, votes,
    /// secret roles and items all work without special cases. Everything sent to it is thrown away.
    /// </summary>
    public sealed class BotConnection : NetworkConnectionToClient
    {
        private static int _nextId = -1000;

        public BotConnection() : base(_nextId--, "bot")
        {
            isAuthenticated = true;
        }

        protected override void SendToTransport(ArraySegment<byte> segment, int channelId = Channels.Reliable)
        {
        }

        protected override void UpdatePing()
        {
        }

        public override void Disconnect()
        {
            isReady = false;
        }
    }
}
