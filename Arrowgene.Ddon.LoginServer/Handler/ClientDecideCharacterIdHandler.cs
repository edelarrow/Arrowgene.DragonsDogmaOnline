using Arrowgene.Ddon.Server;
using Arrowgene.Ddon.Server.Network;
using Arrowgene.Ddon.Shared.Entity.PacketStructure;
using Arrowgene.Ddon.Shared.Entity.Structure;
using Arrowgene.Ddon.Shared.Model;
using Arrowgene.Logging;

namespace Arrowgene.Ddon.LoginServer.Handler
{
    public class ClientDecideCharacterIdHandler : LoginRequestPacketQueueHandler<C2LDecideCharacterIdReq, L2CDecideCharacterIdRes>
    {
        private static readonly ServerLogger Logger =
            LogProvider.Logger<ServerLogger>(typeof(ClientDecideCharacterIdHandler));

        public ClientDecideCharacterIdHandler(DdonLoginServer server) : base(server)
        {
            foreach (ServerInfo serverListInfo in Server.AssetRepository.ServerList)
            {
                Logger.Info(
                    $"Asset GameServer Entry:{serverListInfo.Id} \"{serverListInfo.Name}\" {serverListInfo.Addr}:{serverListInfo.Port}");
            }
        }

        public override PacketQueue Handle(LoginClient client, C2LDecideCharacterIdReq request)
        {
            // The session key carries this character ID and the game server loads whichever character it names, so
            // without this check a logged-in player could enter the game as another account's character.
            if (client.Account == null)
            {
                throw new ResponseErrorException(ErrorCode.ERROR_CODE_AUTH_NOT_LOGIN,
                    $"[SECURITY] Refused character {request.CharacterId}: the connection has not logged in", true);
            }

            if (!AccountCharacters.IsOwnCharacter(Database, client.Account.Id, request.CharacterId))
            {
                throw new ResponseErrorException(ErrorCode.ERROR_CODE_CHARACTER_DATA_INVALID_CHARACTER_ID,
                    $"[SECURITY] Refused character {request.CharacterId}: it is not a character of account {client.Account.Id}", true);
            }

            PacketQueue packetQueue = new();

            client.SelectedCharacterId = request.CharacterId;

            client.Enqueue(new L2CDecideCharacterIdRes()
            {
                CharacterId = request.CharacterId,
                WaitNum = request.WaitNum
            }, packetQueue);

            // TODO: Figure out packet.Structure.RotationServerId. Always a 2?

            CDataGameServerListInfo serverListInfo = Server.LoginQueueManager.GetBalancedServer();

            if (serverListInfo is not null)
            {
                Logger.Info(client, $"Connecting To: {serverListInfo.Addr}:{serverListInfo.Port}");

                client.Enqueue(new L2CNextConnectionServerNtc()
                {
                    ServerList = serverListInfo,
                    Counter = request.Counter
                }, packetQueue);
            }
            else
            {
                var currentQueue = Server.LoginQueueManager.Enqueue(client.Account.Id);
                client.Enqueue(new L2CLoginWaitNumNtc()
                {
                    WaitNum = (uint)currentQueue
                }, packetQueue);
            }

            return packetQueue;
        }

        
    }
}
