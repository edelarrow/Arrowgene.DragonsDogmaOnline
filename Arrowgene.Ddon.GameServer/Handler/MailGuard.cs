using System.Data.Common;
using Arrowgene.Ddon.Database;
using Arrowgene.Ddon.Shared.Model;

namespace Arrowgene.Ddon.GameServer.Handler
{
    /// <summary>
    /// Login and ownership checks for the mail handlers. The mail handlers act on whatever mail ID the client sends, so
    /// without these checks a client could read or delete another character's mail, or claim the items attached to
    /// another character's system mail, even before logging in. These helpers require a logged-in character that owns
    /// the mail; a request that fails is refused and logged as [SECURITY], and the mail action never runs.
    /// Takes the Character (null before login) rather than the GameClient, so the checks can be unit tested.
    /// </summary>
    public static class MailGuard
    {
        /// <summary>Returns the player mail only if the logged-in character owns it; throws otherwise.</summary>
        public static MailMessage RequireOwnPlayerMail(Character character, IDatabase database, ulong messageId, DbConnection connection = null)
        {
            RequireLogin(character);
            return RequireOwner(character, database.SelectMailMessage(messageId, connection), messageId, "mail");
        }

        /// <summary>Returns the system mail only if the logged-in character owns it; throws otherwise.</summary>
        public static MailMessage RequireOwnSystemMail(Character character, IDatabase database, ulong messageId)
        {
            RequireLogin(character);
            return RequireOwner(character, database.SelectSystemMailMessage(messageId), messageId, "system mail");
        }

        private static void RequireLogin(Character character)
        {
            if (character == null)
            {
                // Close the connection: a real client never sends a mail request before it has logged in.
                throw new ResponseErrorException(ErrorCode.ERROR_CODE_MAIL_NOT_FOUND,
                    "[SECURITY] Refused a mail request from a connection that has not logged in", true);
            }
        }

        private static MailMessage RequireOwner(Character character, MailMessage mail, ulong messageId, string what)
        {
            // A missing row comes back as an empty MailMessage (MessageId 0), so the id check also catches "not found".
            if (mail == null || mail.MessageId != messageId || mail.CharacterId != character.CharacterId)
            {
                throw new ResponseErrorException(ErrorCode.ERROR_CODE_MAIL_NOT_FOUND,
                    $"[SECURITY] Refused {what} {messageId}: it is not a mail of character {character.CharacterId}");
            }
            return mail;
        }
    }
}
