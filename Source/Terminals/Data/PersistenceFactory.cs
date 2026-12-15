using System;
using Terminals.Configuration;
using Terminals.Connections;
using Terminals.Data.DB;
using Terminals.Data.Sql;

namespace Terminals.Data
{
    internal class PersistenceFactory
    {
        private readonly Settings settings;

        private readonly FavoriteIcons favoriteIcons;

        private readonly ConnectionManager connectionManager;

        private readonly DbDialects dialects;

        public PersistenceFactory(Settings settings, ConnectionManager connectionManager, FavoriteIcons favoriteIcons)
            : this(settings, connectionManager, favoriteIcons, new DbDialects())
        {
        }

        internal PersistenceFactory(Settings settings, ConnectionManager connectionManager,
            FavoriteIcons favoriteIcons, DbDialects dialects)
        {
            this.settings = settings;
            this.favoriteIcons = favoriteIcons;
            this.connectionManager = connectionManager;
            this.dialects = dialects;
        }

        internal IPersistence CreatePersistence()
        {
            try
            {
                var persistence = this.CreateNewInstance();
                this.settings.PersistenceSecurity = persistence.Security;
                return persistence;
            }
            catch (Exception exception)
            {
                Logging.Fatal("Persistence layer failed to load", exception);
                throw;
            }
        }

        private IPersistence CreateNewInstance()
        {
            if (this.settings.PersistenceType == FilePersistence.TYPE_ID)
                return this.CreateFilePersistence();

            IDbDialect dialect = this.dialects.Find(this.settings.DatabaseProvider);
            if (dialect != null)
                return new SqlPersistence(this.favoriteIcons, this.connectionManager, dialect);

            // e.g. configuration created by newer version, behave like the database isn't available
            Logging.Error(string.Format("Database provider '{0}' isn't supported. Fall back to File persistence",
                this.settings.DatabaseProvider));
            return this.CreateFilePersistence();
        }

        private FilePersistence CreateFilePersistence()
        {
            return new FilePersistence(new PersistenceSecurity(), this.favoriteIcons, this.connectionManager);
        }

        internal IPersistence AuthenticateByMasterPassword(IPersistence persistence, IStartupUi startupUi)
        {
            bool authenticated = persistence.Security.Authenticate(startupUi.KnowsUserPassword);

            if (!authenticated)
                startupUi.Exit();

            bool initialized = persistence.Initialize();

            if (!initialized)
            {
               return this.TryFallbackToPrimaryPersistence(persistence, startupUi);
            }

            persistence.Security.UpgradeKeyDerivationIfRequired();
            return persistence;
        }

        private IPersistence TryFallbackToPrimaryPersistence(IPersistence persistence, IStartupUi startupUi)
        {
            bool fallbackInitialized = false;
            IPersistence newPersistence = null;

            if (persistence.TypeId != FilePersistence.TYPE_ID && startupUi.UserWantsFallback())
            {
                newPersistence = this.FallBackToPrimaryPersistence(persistence.Security);
                fallbackInitialized = newPersistence.Initialize();
            }

            if (!fallbackInitialized)
                startupUi.Exit();
            else
                newPersistence.Security.UpgradeKeyDerivationIfRequired();

            return newPersistence;
        }

        /// <summary>
        /// Fall back to file persistence, in case of not available database
        /// </summary>
        private FilePersistence FallBackToPrimaryPersistence(PersistenceSecurity security)
        {
            Logging.Fatal("SQL Persistence layer failed to load. Fall back to File persistence");
            var newSecurity = new PersistenceSecurity(security);
            var persistence = new FilePersistence(newSecurity, this.favoriteIcons, this.connectionManager);
            this.settings.PersistenceSecurity = newSecurity;
            return persistence;
        }
    }
}
