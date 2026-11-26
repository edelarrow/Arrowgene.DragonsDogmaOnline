using System;
using System.IO;
using System.Runtime.CompilerServices;
using Arrowgene.Ddon.Database.Model;
using Arrowgene.Ddon.LoginServer;
using Arrowgene.Ddon.LoginServer.Handler;
using Arrowgene.Ddon.Server;
using Arrowgene.Ddon.Server.Network;
using Arrowgene.Ddon.Server.Scripting.utils;
using Arrowgene.Ddon.Shared;
using Arrowgene.Ddon.Shared.Entity.PacketStructure;
using Arrowgene.Ddon.Shared.Model;
using Arrowgene.Ddon.Shared.Network;
using Arrowgene.Ddon.Test.Database;
using Xunit;

namespace Arrowgene.Ddon.Test.LoginServer
{
    /// <summary>
    /// The login server must not run a request before the connection has logged in, and a logged-in account may only
    /// delete or choose one of its own characters.
    /// </summary>
    public class LoginSecurityTest : IDisposable
    {
        private readonly ScratchDatabase _db;
        private readonly DdonLoginServer _server;
        private readonly Account _accountA;
        private readonly Account _accountB;
        private readonly uint _characterA;
        private readonly uint _characterB;

        public LoginSecurityTest()
        {
            _db = new ScratchDatabase();
            _server = new DdonLoginServer(new LoginServerSetting(), new GameSettings(new ScriptableSettings()),
                _db.Database, new AssetRepository(Path.Combine(Util.ExecutingDirectory(), "Files", "Assets")));

            _accountA = _db.CreateAccount("account_a");
            _accountB = _db.CreateAccount("account_b");
            _characterA = _db.CreateCharacter(_accountA.Id, "Alpha");
            _characterB = _db.CreateCharacter(_accountB.Id, "Bravo");
        }

        public void Dispose()
        {
            _server.LoginQueueManager.Dispose();
            _db.Dispose();
        }

        [Fact]
        public void IsOwnCharacter_OnlyForTheAccountsOwnCharacters()
        {
            Assert.True(AccountCharacters.IsOwnCharacter(_db.Database, _accountA.Id, _characterA));
            Assert.True(AccountCharacters.IsOwnCharacter(_db.Database, _accountB.Id, _characterB));

            Assert.False(AccountCharacters.IsOwnCharacter(_db.Database, _accountA.Id, _characterB));
            Assert.False(AccountCharacters.IsOwnCharacter(_db.Database, _accountB.Id, _characterA));
            Assert.False(AccountCharacters.IsOwnCharacter(_db.Database, _accountA.Id, 0));
            Assert.False(AccountCharacters.IsOwnCharacter(_db.Database, _accountA.Id, 999999));
        }

        [Fact]
        public void LoginRequiredHandler_BeforeLogin_HandlerNeverRuns()
        {
            LoginRequiredHandler gate = new LoginRequiredHandler(new DeleteCharacterHandler(_server));
            LoginClient client = NewClient(null);

            // Several deletes in a row from a connection that never logged in.
            gate.Handle(client, DeletePacket(_characterA));
            gate.Handle(client, DeletePacket(_characterB));

            Assert.True(client.RefusedBeforeLogin);
            Assert.True(CharacterExists(_accountA, _characterA));
            Assert.True(CharacterExists(_accountB, _characterB));
        }

        [Fact]
        public void LoginRequiredHandler_AfterLogin_HandlerRuns()
        {
            RecordingHandler inner = new RecordingHandler();
            LoginRequiredHandler gate = new LoginRequiredHandler(inner);
            LoginClient client = NewClient(_accountA);

            gate.Handle(client, DeletePacket(_characterA));

            Assert.Equal(1, inner.Calls);
            Assert.Equal(inner.Id, gate.Id);
            Assert.False(client.RefusedBeforeLogin);
        }

        [Fact]
        public void DeleteCharacter_WithoutLogin_IsRefused()
        {
            DeleteCharacterHandler handler = new DeleteCharacterHandler(_server);

            ResponseErrorException ex = Assert.Throws<ResponseErrorException>(() =>
                handler.Handle(NewClient(null), new C2LDeleteCharacterInfoReq { CharacterId = _characterA }));

            Assert.Equal(ErrorCode.ERROR_CODE_AUTH_NOT_LOGIN, ex.ErrorCode);
            Assert.True(ex.Critical);
            Assert.True(CharacterExists(_accountA, _characterA));
        }

        [Fact]
        public void DeleteCharacter_AnotherAccountsCharacter_IsRefused()
        {
            DeleteCharacterHandler handler = new DeleteCharacterHandler(_server);

            ResponseErrorException ex = Assert.Throws<ResponseErrorException>(() =>
                handler.Handle(NewClient(_accountB), new C2LDeleteCharacterInfoReq { CharacterId = _characterA }));

            Assert.Equal(ErrorCode.ERROR_CODE_CHARACTER_DATA_INVALID_CHARACTER_ID, ex.ErrorCode);
            Assert.True(ex.Critical);
            Assert.True(CharacterExists(_accountA, _characterA));
        }

        [Fact]
        public void DeleteCharacter_OwnCharacter_IsDeleted()
        {
            DeleteCharacterHandler handler = new DeleteCharacterHandler(_server);

            handler.Handle(NewClient(_accountA), new C2LDeleteCharacterInfoReq { CharacterId = _characterA });

            Assert.False(CharacterExists(_accountA, _characterA));
            Assert.True(CharacterExists(_accountB, _characterB));
        }

        [Fact]
        public void DecideCharacterId_WithoutLoginOrAnotherAccountsCharacter_IsRefused()
        {
            ClientDecideCharacterIdHandler handler = new ClientDecideCharacterIdHandler(_server);

            ResponseErrorException notLoggedIn = Assert.Throws<ResponseErrorException>(() =>
                handler.Handle(NewClient(null), new C2LDecideCharacterIdReq { CharacterId = _characterA }));
            Assert.Equal(ErrorCode.ERROR_CODE_AUTH_NOT_LOGIN, notLoggedIn.ErrorCode);

            LoginClient client = NewClient(_accountB);
            ResponseErrorException notOwn = Assert.Throws<ResponseErrorException>(() =>
                handler.Handle(client, new C2LDecideCharacterIdReq { CharacterId = _characterA }));
            Assert.Equal(ErrorCode.ERROR_CODE_CHARACTER_DATA_INVALID_CHARACTER_ID, notOwn.ErrorCode);
            Assert.True(notOwn.Critical);
            Assert.Equal(0u, client.SelectedCharacterId);
        }

        [Fact]
        public void GetGameSessionKey_NeedsLoginAndAChosenCharacter()
        {
            ClientGetGameSessionKeyHandler handler = new ClientGetGameSessionKeyHandler(_server);

            ResponseErrorException notLoggedIn = Assert.Throws<ResponseErrorException>(() =>
                handler.Handle(NewClient(null), new C2LGetGameSessionKeyReq()));
            Assert.Equal(ErrorCode.ERROR_CODE_AUTH_NOT_LOGIN, notLoggedIn.ErrorCode);

            LoginClient client = NewClient(_accountA);
            ResponseErrorException noCharacter = Assert.Throws<ResponseErrorException>(() =>
                handler.Handle(client, new C2LGetGameSessionKeyReq()));
            Assert.Equal(ErrorCode.ERROR_CODE_AUTH_SESSION_KEY_GENERATE, noCharacter.ErrorCode);

            // Set by ClientDecideCharacterIdHandler once it has checked the character.
            client.SelectedCharacterId = _characterA;
            L2CGetGameSessionKeyRes res = handler.Handle(client, new C2LGetGameSessionKeyReq());

            GameToken token = _db.Database.SelectToken(res.SessionKey);
            Assert.NotNull(token);
            Assert.Equal(_accountA.Id, token.AccountId);
            Assert.Equal(_characterA, token.CharacterId);
        }

        /// <summary>
        /// LoginClient's constructor needs a live connection. These tests never send anything, so a client without one
        /// is enough: the code under test reads Account and SelectedCharacterId, refuses by throwing, and Close() on an
        /// empty connection handle does nothing.
        /// </summary>
        private static LoginClient NewClient(Account account)
        {
            LoginClient client = (LoginClient)RuntimeHelpers.GetUninitializedObject(typeof(LoginClient));
            // Client's finalizer logs through a logger that only its constructor sets.
            GC.SuppressFinalize(client);
            client.Account = account;
            return client;
        }

        private static StructurePacket<C2LDeleteCharacterInfoReq> DeletePacket(uint characterId)
        {
            return new StructurePacket<C2LDeleteCharacterInfoReq>(new C2LDeleteCharacterInfoReq { CharacterId = characterId });
        }

        private bool CharacterExists(Account account, uint characterId)
        {
            return _db.Database.SelectCharactersByAccountId(account.Id, GameMode.Normal)
                .Exists(character => character.CharacterId == characterId);
        }

        private sealed class RecordingHandler : IPacketHandler<LoginClient>
        {
            public int Calls { get; private set; }

            public PacketId Id => PacketId.C2L_DELETE_CHARACTER_INFO_REQ;

            public void Handle(LoginClient client, IPacket packet)
            {
                Calls++;
            }

            public void Dispose()
            {
            }
        }
    }
}
