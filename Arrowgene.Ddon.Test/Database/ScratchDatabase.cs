using System;
using System.Data.SQLite;
using System.IO;
using Arrowgene.Ddon.Database;
using Arrowgene.Ddon.Database.Model;
using Arrowgene.Ddon.Shared.Model;

namespace Arrowgene.Ddon.Test.Database
{
    /// <summary>
    /// A file-based SQLite database in its own temporary folder. The in-memory SQLite database is shared by every
    /// instance in the process, so tests that use this one can run in parallel with each other and with the tests that
    /// use the in-memory database.
    /// </summary>
    public sealed class ScratchDatabase : IDisposable
    {
        private readonly string _folder;

        public ScratchDatabase()
        {
            _folder = Path.Combine(Path.GetTempPath(), $"ddon-test-{Guid.NewGuid():N}");
            string scriptFolder = Path.Combine(_folder, "Script");
            Directory.CreateDirectory(scriptFolder);
            File.Copy(Path.Combine(new DatabaseSetting().DatabaseFolder, "Script", "schema_sqlite.sql"),
                Path.Combine(scriptFolder, "schema_sqlite.sql"));

            Database = DdonDatabaseBuilder.BuildSqLite(new DatabaseSetting
            {
                DatabaseFolder = _folder,
                EnablePooling = false,
                EnableTracing = false
            });
        }

        public IDatabase Database { get; }

        public Account CreateAccount(string name)
        {
            return Database.CreateAccount(name, $"{name}@test.invalid", "hash", "token")
                   ?? throw new InvalidOperationException($"Failed to create account {name}");
        }

        public uint CreateCharacter(int accountId, string firstName)
        {
            Character character = new Character
            {
                FirstName = firstName,
                LastName = "Test",
                AccountId = accountId,
                Job = JobId.Fighter,
                GameMode = GameMode.Normal
            };
            character.Storage.AddStorage(StorageType.StorageBoxNormal, new Storage(StorageType.StorageBoxNormal, 100));

            if (!Database.CreateCharacter(character))
            {
                throw new InvalidOperationException($"Failed to create character {firstName}");
            }

            return character.CharacterId;
        }

        public void Dispose()
        {
            Database.Stop();
            SQLiteConnection.ClearAllPools();
            try
            {
                Directory.Delete(_folder, true);
            }
            catch (IOException)
            {
                // Best effort: the folder is in the temp directory.
            }
            catch (UnauthorizedAccessException)
            {
                // Best effort: the folder is in the temp directory.
            }
        }
    }
}
