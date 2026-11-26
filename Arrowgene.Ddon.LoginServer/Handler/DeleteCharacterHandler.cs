using Arrowgene.Ddon.Server;
using Arrowgene.Ddon.Shared.Entity.PacketStructure;
using Arrowgene.Ddon.Shared.Model;
using Arrowgene.Logging;

namespace Arrowgene.Ddon.LoginServer.Handler
{
    public class DeleteCharacterHandler : LoginRequestPacketHandler<C2LDeleteCharacterInfoReq, L2CDeleteCharacterInfoRes>
    {
        private static readonly ServerLogger Logger = LogProvider.Logger<ServerLogger>(typeof(DeleteCharacterHandler));

        public DeleteCharacterHandler(DdonLoginServer server) : base(server)
        {
        }

        public override L2CDeleteCharacterInfoRes Handle(LoginClient client, C2LDeleteCharacterInfoReq request)
        {
            // Without these checks any connection, logged in or not, could delete any character by its ID.
            // Only a logged-in account may delete, and only one of its own characters.
            if (client.Account == null)
            {
                throw new ResponseErrorException(ErrorCode.ERROR_CODE_AUTH_NOT_LOGIN,
                    $"[SECURITY] Refused to delete character {request.CharacterId}: the connection has not logged in", true);
            }

            if (!AccountCharacters.IsOwnCharacter(Database, client.Account.Id, request.CharacterId))
            {
                throw new ResponseErrorException(ErrorCode.ERROR_CODE_CHARACTER_DATA_INVALID_CHARACTER_ID,
                    $"[SECURITY] Refused to delete character {request.CharacterId}: it is not a character of account {client.Account.Id}", true);
            }

            if (!Database.DeleteCharacter(request.CharacterId))
            {
                throw new ResponseErrorException(ErrorCode.ERROR_CODE_CHARACTER_INTERNAL, $"Failed to delete character with ID: {request.CharacterId}");
            }
            else
            {
                Logger.Info(client, $"Deleted character with ID: {request.CharacterId}");
            }

            return new();
        }
    }
}
