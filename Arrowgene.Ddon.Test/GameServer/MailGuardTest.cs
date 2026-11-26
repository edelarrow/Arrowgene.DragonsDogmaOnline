using System;
using Arrowgene.Ddon.GameServer.Handler;
using Arrowgene.Ddon.Shared.Model;
using Arrowgene.Ddon.Test.Database;
using Xunit;

namespace Arrowgene.Ddon.Test.GameServer
{
    /// <summary>
    /// The mail handlers act on the mail ID the client sends. MailGuard lets only the logged-in character that owns the
    /// mail through.
    /// </summary>
    public class MailGuardTest : IDisposable
    {
        private const string PlayerMailBody = "player mail body";
        private const string SystemMailBody = "system mail body";

        private readonly ScratchDatabase _db;
        private readonly Character _owner;
        private readonly Character _other;
        private readonly ulong _playerMailId;
        private readonly ulong _systemMailId;

        public MailGuardTest()
        {
            _db = new ScratchDatabase();
            _owner = new Character { CharacterId = _db.CreateCharacter(_db.CreateAccount("mail_owner").Id, "Owner") };
            _other = new Character { CharacterId = _db.CreateCharacter(_db.CreateAccount("mail_other").Id, "Other") };

            MailMessage playerMail = new MailMessage
            {
                CharacterId = _owner.CharacterId,
                MessageState = MailState.Unopened,
                Title = "title",
                Body = PlayerMailBody,
                SendDate = (ulong)DateTimeOffset.UtcNow.ToUnixTimeSeconds()
            };
            playerMail.BaseInfo.CharacterId = _other.CharacterId;
            _playerMailId = (ulong)_db.Database.InsertMailMessage(playerMail);

            _systemMailId = (ulong)_db.Database.InsertSystemMailMessage(new MailMessage
            {
                CharacterId = _owner.CharacterId,
                MessageState = MailState.Unopened,
                SenderName = "System",
                Title = "title",
                Body = SystemMailBody,
                SendDate = (ulong)DateTimeOffset.UtcNow.ToUnixTimeSeconds()
            });
        }

        public void Dispose()
        {
            _db.Dispose();
        }

        [Fact]
        public void PlayerMail_Owner_GetsTheMail()
        {
            MailMessage mail = MailGuard.RequireOwnPlayerMail(_owner, _db.Database, _playerMailId);

            Assert.Equal(_playerMailId, mail.MessageId);
            Assert.Equal(PlayerMailBody, mail.Body);
        }

        [Fact]
        public void PlayerMail_AnotherCharacter_IsRefused()
        {
            // The other character sent this mail, but it belongs to the recipient.
            AssertRefused(() => MailGuard.RequireOwnPlayerMail(_other, _db.Database, _playerMailId), closesConnection: false);
        }

        [Fact]
        public void PlayerMail_MissingMail_IsRefused()
        {
            AssertRefused(() => MailGuard.RequireOwnPlayerMail(_owner, _db.Database, 999999), closesConnection: false);
            AssertRefused(() => MailGuard.RequireOwnPlayerMail(_owner, _db.Database, 0), closesConnection: false);
        }

        [Fact]
        public void SystemMail_Owner_GetsTheMail()
        {
            MailMessage mail = MailGuard.RequireOwnSystemMail(_owner, _db.Database, _systemMailId);

            Assert.Equal(_systemMailId, mail.MessageId);
            Assert.Equal(SystemMailBody, mail.Body);
        }

        [Fact]
        public void SystemMail_AnotherCharacter_IsRefused()
        {
            AssertRefused(() => MailGuard.RequireOwnSystemMail(_other, _db.Database, _systemMailId), closesConnection: false);
        }

        [Fact]
        public void SystemMail_MissingMail_IsRefused()
        {
            AssertRefused(() => MailGuard.RequireOwnSystemMail(_owner, _db.Database, 999999), closesConnection: false);
            AssertRefused(() => MailGuard.RequireOwnSystemMail(_owner, _db.Database, 0), closesConnection: false);
        }

        [Fact]
        public void BeforeLogin_IsRefusedAndClosesTheConnection()
        {
            AssertRefused(() => MailGuard.RequireOwnPlayerMail(null, _db.Database, _playerMailId), closesConnection: true);
            AssertRefused(() => MailGuard.RequireOwnSystemMail(null, _db.Database, _systemMailId), closesConnection: true);
        }

        private static void AssertRefused(Func<MailMessage> request, bool closesConnection)
        {
            ResponseErrorException ex = Assert.Throws<ResponseErrorException>(() => request());
            Assert.Equal(ErrorCode.ERROR_CODE_MAIL_NOT_FOUND, ex.ErrorCode);
            Assert.Equal(closesConnection, ex.Critical);
        }
    }
}
