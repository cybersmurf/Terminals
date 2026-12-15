using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using Terminals.Common.Connections;
using Terminals.Data.Credentials;
using Terminals.Data.DB.Access;
using Terminals.Data.Sql;
using Terminals.Security;

namespace Terminals.Data.DB
{
    internal class DatabasePasswordUpdate
    {
        private const string SELECT_CREDENTIALS =
            "SELECT [Id], [EncryptedUserName], [EncryptedDomain], [EncryptedPassword] FROM [CredentialBase]";

        private const string UPDATE_CREDENTIALS =
            @"UPDATE [CredentialBase] SET [EncryptedUserName] = @EncryptedUserName,
              [EncryptedDomain] = @EncryptedDomain, [EncryptedPassword] = @EncryptedPassword
              WHERE [Id] = @Id";

        private const string SELECT_FAVORITE_IDS_BY_PROTOCOL = "SELECT [Id] FROM [Favorites] WHERE [Protocol] = @Protocol";

        private const string SELECT_PROTOCOL_PROPERTIES = "SELECT [ProtocolProperties] FROM [Favorites] WHERE [Id] = @Id";

        private const string UPDATE_PROTOCOL_PROPERTIES =
            "UPDATE [Favorites] SET [ProtocolProperties] = @ProtocolProperties WHERE [Id] = @Id";

        private SqlPersistenceSecurity persistenceSecurity;

        private string newStoredKey = string.Empty;

        private string newKeyMaterial;

        private DbSession session;

        /// <summary>
        /// Passwords are re-encrypted in authenticated format and the database is switched to it.
        /// </summary>
        private bool upgradeFormat;

        /// <summary>
        /// Only for security reasons
        /// </summary>
        private DatabasePasswordUpdate()
        {
        }

        /// <summary>
        /// Re-encrypts all passwords protected by the database password in authenticated format and
        /// switches the database to it. Older versions of Terminals can't read them after that.
        /// </summary>
        internal static TestConnectionResult UpgradePasswordFormat(SqlDatabase database, string databasePassword)
        {
            TestConnectionResult passwordCheck = DatabaseConnections.TestConnection(database, databasePassword);
            if (!passwordCheck.Successful)
                return passwordCheck;

            var update = new DatabasePasswordUpdate { upgradeFormat = true };
            return update.Run(database, databasePassword, databasePassword);
        }

        /// <summary>
        /// Returns true, if the database already uses authenticated format of passwords.
        /// </summary>
        internal static bool UsesAuthenticatedPasswordFormat(SqlDatabase database)
        {
            using (DbSession session = database.Open())
            {
                return DatabaseOptions.GetPasswordFormat(session) >= DatabaseOptions.AUTHENTICATED_PASSWORD_FORMAT;
            }
        }

        /// <summary>
        /// Changes the database password in database of the dialect configured in application settings.
        /// </summary>
        internal static TestConnectionResult UpdateMastrerPassord(string connectionString, string oldPassword, string newPassword)
        {
            return UpdateMastrerPassord(DatabaseConnections.CreateDatabase(connectionString), oldPassword, newPassword);
        }

        internal static TestConnectionResult UpdateMastrerPassord(SqlDatabase database, string oldPassword, string newPassword)
        {
            TestConnectionResult oldPasswordCheck = DatabaseConnections.TestConnection(database, oldPassword);
            if (!oldPasswordCheck.Successful)
                return oldPasswordCheck;

            var update = new DatabasePasswordUpdate();
            return update.Run(database, oldPassword, newPassword);
        }

        private TestConnectionResult Run(SqlDatabase database, string oldPassword, string newPassword)
        {
            try
            {
                this.Configure(database, oldPassword, newPassword);
                this.CommitMasterPasswordInTransaction(database);
                return new TestConnectionResult();
            }
            catch (Exception ex)
            {
                Logging.Error("Unable to update the database master password", ex);
                return new TestConnectionResult(ex.Message);
            }
        }

        private void CommitMasterPasswordInTransaction(SqlDatabase database)
        {
            using (this.session = database.OpenTransaction())
            {
                // dangerous operation, which may break all stored passwords or database access
                this.UpdateStoredPasswords();
                DatabaseOptions.UpdateMasterPasswordHash(this.session, this.newStoredKey);
                if (this.upgradeFormat)
                    DatabaseOptions.UpdatePasswordFormat(this.session, DatabaseOptions.AUTHENTICATED_PASSWORD_FORMAT);
                this.session.Commit();
            }

            this.session = null;
        }

        private void Configure(SqlDatabase database, string oldPassword, string newPassword)
        {
            // persistence doesn't have to be fully configured, we need only the persistence passwords part
            this.persistenceSecurity = new SqlPersistenceSecurity();
            if (!this.persistenceSecurity.UpdateDatabaseKey(database, oldPassword))
                throw new InvalidOperationException("Unable to obtain database key from database.");

            if (this.upgradeFormat)
            {
                // the key stays the same, so running clients are still able to read and write the passwords
                this.persistenceSecurity.UseAuthenticatedEncryption();
                this.newStoredKey = DatabaseConnections.TryGetMasterPasswordHash(database);
            }
            else if (!string.IsNullOrEmpty(newPassword))
            {
                this.newStoredKey = PasswordFunctions2.CalculateStoredMasterPasswordKey(newPassword);
            }

            this.newKeyMaterial = PasswordFunctions2.CalculateMasterPasswordKey(newPassword, this.newStoredKey);
        }

        private void UpdateStoredPasswords()
        {
            this.UpdateCredentialBasePasswords();
            List<int> rdpFavoriteIds = this.session.Query<int>(SELECT_FAVORITE_IDS_BY_PROTOCOL,
                new { Protocol = KnownConnectionConstants.RDP });
            this.UpdateFavoriteProtocolPasswords(rdpFavoriteIds);
        }

        private void UpdateFavoriteProtocolPasswords(List<int> rdpFavorites)
        {
            foreach (int favoriteId in rdpFavorites)
            {
                // there is no other choice, we have to download the properties content
                // end replace the passwords xml element content
                var favoriteParameter = new { Id = favoriteId };
                string rdpOptions = this.session.QueryFirstOrDefault<string>(SELECT_PROTOCOL_PROPERTIES, favoriteParameter);
                if (string.IsNullOrEmpty(rdpOptions))
                    continue;

                rdpOptions = this.UpdateThePropertiesPassword(rdpOptions);
                this.session.Execute(UPDATE_PROTOCOL_PROPERTIES, new { Id = favoriteId, ProtocolProperties = rdpOptions });
            }
        }

        private string UpdateThePropertiesPassword(string rdpOptions)
        {
            var document = XDocument.Parse(rdpOptions);
            if (document.Root == null)
                return rdpOptions;

            XElement tsgwPasswordHash = document.Root.Descendants("EncryptedPassword").First();
            // private favorite, encrypted by its owner
            if (PrivateValueProtection.IsProtected(tsgwPasswordHash.Value))
                return rdpOptions;

            string oldPassword = this.persistenceSecurity.DecryptPersistencePassword(tsgwPasswordHash.Value);
            tsgwPasswordHash.Value = PasswordFunctions2.EncryptPassword(oldPassword, this.newKeyMaterial,
                this.persistenceSecurity.AuthenticatedPersistenceEncryption);
            return document.ToString();
        }

        /// <summary>
        /// both Credential and security passwords are in the same table, updated by this method
        /// </summary>
        private void UpdateCredentialBasePasswords()
        {
            List<DbCredentialBase> stored = this.session.Query<DbCredentialBase>(SELECT_CREDENTIALS);

            foreach (DbCredentialBase credentials in stored)
            {
                // values of private items are encrypted by their owner, not by the database password
                string userName = credentials.EncryptedUserName;
                string domain = credentials.EncryptedDomain;
                string password = credentials.EncryptedPassword;
                credentials.EncryptedUserName = PrivateValueProtection.IsProtected(userName) ? null : userName;
                credentials.EncryptedDomain = PrivateValueProtection.IsProtected(domain) ? null : domain;
                credentials.EncryptedPassword = PrivateValueProtection.IsProtected(password) ? null : password;

                var guarded = new GuardedCredential(credentials, this.persistenceSecurity);
                guarded.UpdatePasswordByNewKeyMaterial(this.newKeyMaterial);

                if (PrivateValueProtection.IsProtected(userName))
                    credentials.EncryptedUserName = userName;
                if (PrivateValueProtection.IsProtected(domain))
                    credentials.EncryptedDomain = domain;
                if (PrivateValueProtection.IsProtected(password))
                    credentials.EncryptedPassword = password;
                this.session.Execute(UPDATE_CREDENTIALS, new
                {
                    credentials.Id,
                    credentials.EncryptedUserName,
                    credentials.EncryptedDomain,
                    credentials.EncryptedPassword
                });
            }
        }
    }
}
