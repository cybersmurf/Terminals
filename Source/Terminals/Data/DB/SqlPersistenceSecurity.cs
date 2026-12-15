using System;
using Terminals.Configuration;
using Terminals.Data.Sql;
using Terminals.Security;

namespace Terminals.Data.DB
{
    /// <summary>
    /// Distinguish between the application master password and persistence master password.
    /// Used only by SqlPersistence. 
    /// </summary>
    internal class SqlPersistenceSecurity : PersistenceSecurity
    {
        private string persistenceKeyMaterial;

        private bool authenticatedEncryption;

        protected override string PersistenceKeyMaterial
        {
            get { return this.persistenceKeyMaterial; }
        }

        /// <summary>
        /// Database can be shared with older versions of Terminals, which can't read the authenticated format,
        /// so it is used only after the database was switched to the authenticated format.
        /// </summary>
        internal override bool AuthenticatedPersistenceEncryption
        {
            get { return this.authenticatedEncryption; }
        }

        /// <summary>
        /// New passwords will be written in authenticated format, used when the database is converted.
        /// </summary>
        internal void UseAuthenticatedEncryption()
        {
            this.authenticatedEncryption = true;
        }

        internal bool UpdateDatabaseKey()
        {
            var settings = Settings.Instance;
            return this.UpdateDatabaseKey(settings.ConnectionString, settings.DatabaseMasterPassword);
        }

        internal bool UpdateDatabaseKey(string connectionString, string databasePassword)
        {
            return this.UpdateDatabaseKey(DatabaseConnections.CreateDatabase(connectionString), databasePassword);
        }

        internal bool UpdateDatabaseKey(SqlDatabase database, string databasePassword)
        {
            try
            {
                string databaseStoredKey;
                int passwordFormat;
                using (DbSession session = database.Open())
                {
                    databaseStoredKey = DatabaseOptions.GetMasterPasswordHash(session);
                    passwordFormat = DatabaseOptions.GetPasswordFormat(session);
                }

                this.persistenceKeyMaterial = PasswordFunctions2.CalculateMasterPasswordKey(databasePassword, databaseStoredKey);
                this.authenticatedEncryption = passwordFormat >= DatabaseOptions.AUTHENTICATED_PASSWORD_FORMAT;
                return true;
            }
            catch
            {
                Logging.Error("Unable to obtain database key from database");
                return false;
            }
        }
    }
}