using Arrowgene.Ddon.Server;
using Arrowgene.Ddon.Server.Network;
using Arrowgene.Ddon.Shared.Network;
using Arrowgene.Logging;

namespace Arrowgene.Ddon.LoginServer
{
    /// <summary>
    /// Runs the handler it wraps only for a connection that has logged in (client.Account is set). A packet from a
    /// connection that has not logged in closes the connection, and the handler never runs.
    /// Without it every packet reaches its handler whether the connection has logged in or not: the handshake check in
    /// Client.Send only holds back replies, it never stops a request from being handled.
    /// </summary>
    public class LoginRequiredHandler : IPacketHandler<LoginClient>
    {
        private static readonly ServerLogger Logger = LogProvider.Logger<ServerLogger>(typeof(LoginRequiredHandler));

        private readonly IPacketHandler<LoginClient> _handler;

        public LoginRequiredHandler(IPacketHandler<LoginClient> handler)
        {
            _handler = handler;
        }

        public PacketId Id => _handler.Id;

        public void Handle(LoginClient client, IPacket packet)
        {
            if (client.Account != null)
            {
                _handler.Handle(client, packet);
                return;
            }

            // Several packets can arrive in one read: one line and one close per connection.
            if (client.RefusedBeforeLogin)
            {
                return;
            }

            client.RefusedBeforeLogin = true;
            Logger.Error(client, $"[SECURITY] {Id.Name} before login. Closing the connection; the request was not run.");
            client.Close();
        }

        public void Dispose()
        {
            _handler.Dispose();
        }
    }
}
