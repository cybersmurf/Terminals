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

        protected override string PersistenceKeyMaterial
        {
            get { return this.persistenceKeyMaterial; }
        }

        /// <summary>
        /// Database can be shared with older versions of Terminals, which can't read the authenticated format.
        /// </summary>
        internal override bool AuthenticatedPersistenceEncryption
        {
            get { return false; }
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
                string databaseStoredKey = DatabaseConnections.TryGetMasterPasswordHash(database);
                this.persistenceKeyMaterial = PasswordFunctions2.CalculateMasterPasswordKey(databasePassword, databaseStoredKey);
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