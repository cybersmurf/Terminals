using System;
using System.Data.Common;
using Terminals.Data.Sql;
using Unified;

namespace Terminals.Data.DB
{
    internal partial class DbFavorite : IFavorite
    {
        /// <summary>
        /// Lazy loading for favorite details (security, display options, execute before connect
        /// and protocol properties). Details are stored in separate tables.
        /// </summary>
        internal class FavoriteDetails
        {
            private const string SELECT_SECURITY =
                "SELECT [CredentialId], [CredentialBaseId] FROM [Security] WHERE [FavoriteId] = @FavoriteId";

            private const string SELECT_CREDENTIAL_BASE =
                @"SELECT [Id], [EncryptedUserName], [EncryptedDomain], [EncryptedPassword]
                  FROM [CredentialBase] WHERE [Id] = @Id";

            private const string SELECT_DISPLAY =
                @"SELECT [FavoriteId], [Height], [Width], [Size], [Colors]
                  FROM [DisplayOptions] WHERE [FavoriteId] = @FavoriteId";

            private const string SELECT_EXECUTE =
                @"SELECT [FavoriteId], [Enabled] AS [Execute], [Command], [CommandArguments], [InitialDirectory], [WaitForExit]
                  FROM [BeforeConnectExecute] WHERE [FavoriteId] = @FavoriteId";

            private const string SELECT_PROTOCOL_PROPERTIES =
                "SELECT [ProtocolProperties] FROM [Favorites] WHERE [Id] = @Id";

            private const string INSERT_CREDENTIAL_BASE =
                @"INSERT INTO [CredentialBase] ([EncryptedUserName], [EncryptedDomain], [EncryptedPassword])
                  VALUES (@EncryptedUserName, @EncryptedDomain, @EncryptedPassword)";

            private const string UPDATE_CREDENTIAL_BASE =
                @"UPDATE [CredentialBase] SET [EncryptedUserName] = @EncryptedUserName,
                  [EncryptedDomain] = @EncryptedDomain, [EncryptedPassword] = @EncryptedPassword
                  WHERE [Id] = @Id";

            private const string UPDATE_SECURITY =
                @"UPDATE [Security] SET [CredentialId] = @CredentialId, [CredentialBaseId] = @CredentialBaseId
                  WHERE [FavoriteId] = @FavoriteId";

            private const string INSERT_SECURITY =
                @"INSERT INTO [Security] ([FavoriteId], [CredentialId], [CredentialBaseId])
                  VALUES (@FavoriteId, @CredentialId, @CredentialBaseId)";

            private const string UPDATE_DISPLAY =
                @"UPDATE [DisplayOptions] SET [Height] = @Height, [Width] = @Width, [Size] = @Size, [Colors] = @Colors
                  WHERE [FavoriteId] = @FavoriteId";

            private const string INSERT_DISPLAY =
                @"INSERT INTO [DisplayOptions] ([FavoriteId], [Height], [Width], [Size], [Colors])
                  VALUES (@FavoriteId, @Height, @Width, @Size, @Colors)";

            private const string UPDATE_EXECUTE =
                @"UPDATE [BeforeConnectExecute] SET [Enabled] = @Enabled, [Command] = @Command,
                  [CommandArguments] = @CommandArguments, [InitialDirectory] = @InitialDirectory,
                  [WaitForExit] = @WaitForExit
                  WHERE [FavoriteId] = @FavoriteId";

            private const string INSERT_EXECUTE =
                @"INSERT INTO [BeforeConnectExecute] ([FavoriteId], [Enabled], [Command], [CommandArguments],
                  [InitialDirectory], [WaitForExit])
                  VALUES (@FavoriteId, @Enabled, @Command, @CommandArguments, @InitialDirectory, @WaitForExit)";

            private readonly DbFavorite favorite;

            internal DataDispatcher Dispatcher { get; set; }

            internal DbSecurityOptions Security { get; private set; }

            internal DbBeforeConnectExecute ExecuteBeforeConnect { get; private set; }

            internal DbDisplayOptions Display { get; private set; }

            private bool protocolPropertiesLoaded;

            /// <summary>
            /// Gets the flag, if the protocol properties in memory are the actual value,
            /// which has to be stored. Otherwise they weren't loaded from database yet.
            /// </summary>
            internal bool ProtocolPropertiesLoaded
            {
                get
                {
                    return this.favorite.isNewlyCreated || this.protocolPropertiesLoaded;
                }
            }

            /// <summary>
            /// Gets the flag indicating, if the details are loaded (all of them are loaded at once).
            /// </summary>
            internal bool Loaded
            {
                get
                {
                    return this.Security != null;
                }
            }

            internal FavoriteDetails(DbFavorite favorite)
            {
                this.favorite = favorite;
            }

            internal void Load()
            {
                if (!this.Loaded && !this.favorite.isNewlyCreated)
                    this.LoadDetailsFromDatabase();
            }

            private void LoadDetailsFromDatabase()
            {
                try
                {
                    this.TryLoadDetailsFromDatabase();
                }
                catch (DbException exception)
                {
                    ReleaseReferences(); // rollback loading
                    this.Dispatcher.ReportActionError(LoadDetailsFromDatabase, this.favorite, exception,
                        "Unable to load favorite details from database.\r\nDatabase connection lost.");
                }
            }

            private void TryLoadDetailsFromDatabase()
            {
                int favoriteId = this.favorite.Id;
                var favoriteParameter = new { FavoriteId = favoriteId };

                using (DbSession session = this.favorite.Database.Open())
                {
                    SecurityRow securityRow = session.QueryFirstOrDefault<SecurityRow>(SELECT_SECURITY, favoriteParameter);
                    DbCredentialBase credentialBase = null;
                    if (securityRow != null && securityRow.CredentialBaseId.HasValue)
                        credentialBase = session.QueryFirstOrDefault<DbCredentialBase>(SELECT_CREDENTIAL_BASE,
                            new { Id = securityRow.CredentialBaseId.Value });

                    if (credentialBase != null)
                        credentialBase.FromStored(this.favorite.Access.Protection);

                    DbDisplayOptions display = session.QueryFirstOrDefault<DbDisplayOptions>(SELECT_DISPLAY, favoriteParameter) ??
                        new DbDisplayOptions { FavoriteId = favoriteId };

                    DbBeforeConnectExecute execute = session.QueryFirstOrDefault<DbBeforeConnectExecute>(SELECT_EXECUTE, favoriteParameter) ??
                        new DbBeforeConnectExecute { FavoriteId = favoriteId };

                    var security = new DbSecurityOptions { FavoriteId = favoriteId };
                    security.AssignStores(this.favorite.credentials);
                    int? credentialId = securityRow != null ? securityRow.CredentialId : null;
                    security.LoadFromDatabase(credentialId, credentialBase);

                    this.favorite.Security = security;
                    this.favorite.Display = display;
                    this.favorite.ExecuteBeforeConnect = execute;

                    this.Security = security;
                    this.Display = display;
                    this.ExecuteBeforeConnect = execute;
                }
            }

            internal void LoadFieldsFromReferences()
            {
                this.Security = this.favorite.Security;
                this.Security.AssignStores(this.favorite.credentials);
                this.Display = this.favorite.Display;
                this.ExecuteBeforeConnect = this.favorite.ExecuteBeforeConnect;
            }

            /// <summary>
            /// Stores the details, if they are loaded. The favorite has to be already stored in database.
            /// </summary>
            internal void Save(DbSession session)
            {
                if (!this.Loaded)
                    return;

                int favoriteId = this.favorite.Id;
                this.SaveSecurity(session, favoriteId);

                DbDisplayOptions display = this.Display;
                Upsert(session, UPDATE_DISPLAY, INSERT_DISPLAY, new
                {
                    FavoriteId = favoriteId,
                    display.Height,
                    display.Width,
                    display.Size,
                    display.Colors
                });

                DbBeforeConnectExecute execute = this.ExecuteBeforeConnect;
                Upsert(session, UPDATE_EXECUTE, INSERT_EXECUTE, new
                {
                    FavoriteId = favoriteId,
                    Enabled = execute.Execute,
                    execute.Command,
                    execute.CommandArguments,
                    execute.InitialDirectory,
                    execute.WaitForExit
                });
            }

            private void SaveSecurity(DbSession session, int favoriteId)
            {
                DbCredentialBase credentials = this.Security.CachedCredentials;
                int? credentialBaseId = null;

                if (credentials != null)
                {
                    // values of private favorite are encrypted by its owner
                    object credentialParameters = credentials.ToStoredParameters(this.favorite.Access, this.favorite.IsPrivate);

                    if (this.Security.NewCachedCredentials || credentials.Id == 0)
                        credentials.Id = session.Insert(INSERT_CREDENTIAL_BASE, credentialParameters);
                    else
                        session.Execute(UPDATE_CREDENTIAL_BASE, credentialParameters);

                    credentialBaseId = credentials.Id;
                }

                Upsert(session, UPDATE_SECURITY, INSERT_SECURITY, new
                {
                    FavoriteId = favoriteId,
                    CredentialId = this.Security.StoredCredentialSetId,
                    CredentialBaseId = credentialBaseId
                });

                this.Security.Save();
            }

            private static void Upsert(DbSession session, string updateSql, string insertSql, object parameters)
            {
                if (session.Execute(updateSql, parameters) == 0)
                    session.Execute(insertSql, parameters);
            }

            internal void LoadProtocolProperties()
            {
                try
                {
                    this.TryLoadPotocolProperties();
                }
                catch (DbException exception)
                {
                    this.Dispatcher.ReportActionError(LoadProtocolProperties, this.favorite, exception,
                        "Unable to load favorite protocol properties from database.\r\nDatabase connection lost.");
                }
            }

            private void TryLoadPotocolProperties()
            {
                if (!this.favorite.isNewlyCreated && !this.protocolPropertiesLoaded)
                {
                    ProtocolOptions loaded = this.LoadPropertiesFromDatabase();
                    if (loaded != null)
                        this.favorite.protocolProperties = loaded;

                    this.protocolPropertiesLoaded = true;
                }
            }

            private ProtocolOptions LoadPropertiesFromDatabase()
            {
                using (DbSession session = this.favorite.Database.Open())
                {
                    string serializedProperties = session.QueryFirstOrDefault<string>(SELECT_PROTOCOL_PROPERTIES,
                        new { this.favorite.Id });

                    if (string.IsNullOrEmpty(serializedProperties))
                        return null;

                    Type propertiesType = this.favorite.protocolProperties.GetType();
                    var loaded = Serialize.DeSerializeXML(serializedProperties, propertiesType) as ProtocolOptions;
                    SecurityOptions security = (loaded as IContainsCredentials)?.GetSecurity();
                    if (security != null)
                        this.favorite.Access.Protection.FromStored(security);

                    return loaded;
                }
            }

            /// <summary>
            /// Marks the protocol properties in memory as the actual value, which has to be stored.
            /// </summary>
            internal void MarkProtocolPropertiesLoaded()
            {
                this.protocolPropertiesLoaded = true;
            }

            internal void ReleaseLoadedDetails()
            {
                this.protocolPropertiesLoaded = false;
                this.favorite.toolBarIcon = null;
                this.ReleaseReferences();
            }

            private void ReleaseReferences()
            {
                this.Security = null;
                this.Display = null;
                this.ExecuteBeforeConnect = null;
            }

            internal void UpdateFrom(FavoriteDetails source)
            {
                this.Security.UpdateFrom(source.Security);
                this.Display.UpdateFrom(source.Display);
                this.ExecuteBeforeConnect.UpdateFrom(source.ExecuteBeforeConnect);
            }

            /// <summary>
            /// One row of the Security table.
            /// </summary>
            private class SecurityRow
            {
                public int? CredentialId { get; set; }

                public int? CredentialBaseId { get; set; }
            }
        }

        public void ChangeProtocol(string protocol, ProtocolOptions options)
        {
            this.AssignProtocol(protocol, options);

            // called also from constructor, before the details are created
            if (this.Details != null)
                this.Details.MarkProtocolPropertiesLoaded();
        }

        /// <summary>
        /// Sets the protocol without marking the properties as loaded.
        /// Used to prepare the properties type, before they are loaded from database.
        /// </summary>
        internal void AssignProtocol(string protocol, ProtocolOptions options)
        {
            this.protocol = protocol;
            this.protocolProperties = options;
        }
    }
}
