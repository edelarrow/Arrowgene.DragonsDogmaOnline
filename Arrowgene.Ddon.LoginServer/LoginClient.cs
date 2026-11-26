using Arrowgene.Ddon.Database.Model;
using Arrowgene.Ddon.Server.Network;
using Arrowgene.Networking.SAEAServer;

namespace Arrowgene.Ddon.LoginServer
{
    public class LoginClient : Client
    {
        public LoginClient(ClientHandle clientHandle, PacketFactory packetFactory) : base(clientHandle, packetFactory)
        {
            UpdateIdentity();
        }

        public void UpdateIdentity()
        {
            string newIdentity = $"[LoginClient#{Id}@{ClientHandle.Identity}]";
            if (Account != null)
            {
                newIdentity += $"[Acc:{Account.NormalName}]";
            }

            Identity = newIdentity;
        }

        public Account Account { get; set; }

        public uint SelectedCharacterId { get; set; }

        /// <summary>Set once this connection sent a packet that needs a login before logging in; it is being closed.</summary>
        public bool RefusedBeforeLogin { get; set; }
    }
}
