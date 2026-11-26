using System.Collections.Generic;
using Arrowgene.Ddon.Database;
using Arrowgene.Ddon.Shared.Model;

namespace Arrowgene.Ddon.LoginServer
{
    public static class AccountCharacters
    {
        /// <summary>
        /// True when characterId is one of the account's normal characters: the list the character select screen
        /// shows (GetCharacterListHandler). Bitterblack Maze characters are not on it; deleting a character removes
        /// its maze character too.
        /// </summary>
        public static bool IsOwnCharacter(IDatabase database, int accountId, uint characterId)
        {
            if (characterId == 0)
            {
                return false;
            }

            List<Character> characters = database.SelectCharactersByAccountId(accountId, GameMode.Normal);
            return characters.Exists(character => character.CharacterId == characterId);
        }
    }
}
