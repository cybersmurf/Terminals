using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Terminals.Common.Connections;
using Terminals.Converters;
using Terminals.Data.DB.Access;
using Terminals.Data.History;
using Terminals.Data.Sql;
using Unified;

namespace Terminals.Data.DB
{
    internal partial class DbFavorite : IFavorite, IIntegerKeyEnityty
    {
        private const string INSERT =
            @"INSERT INTO [Favorites] ([Name], [Protocol], [Port], [ServerName], [NewWindow], [DesktopShare], [Notes], [ProtocolProperties]{0})
              VALUES (@Name, @Protocol, @Port, @ServerName, @NewWindow, @DesktopShare, @Notes, @ProtocolProperties{1})";

        private const string INSERT_AUDIT_COLUMNS = ", [ModifiedAt], [ModifiedBy], [ModifiedFrom]";

        private const string INSERT_AUDIT_VALUES = ", @ModifiedAt, @ModifiedBy, @ModifiedFrom";

        private const string INSERT_ACCESS_COLUMNS = ", [OwnerSid], [IsPrivate]";

        private const string INSERT_ACCESS_VALUES = ", @OwnerSid, @IsPrivate";

        private const string SET_ACCESS = ", [OwnerSid] = @OwnerSid, [IsPrivate] = @IsPrivate";

        /// <summary>
        /// {0} additional assignments, {1} additional condition
        /// </summary>
        private const string UPDATE =
            @"UPDATE [Favorites] SET [Name] = @Name, [Protocol] = @Protocol, [Port] = @Port, [ServerName] = @ServerName,
              [NewWindow] = @NewWindow, [DesktopShare] = @DesktopShare, [Notes] = @Notes{0}
              WHERE [Id] = @Id{1}";

        /// <summary>
        /// Changes the row version without change of values, {0} additional assignments
        /// </summary>
        private const string TOUCH = "UPDATE [Favorites] SET [Name] = [Name]{0} WHERE [Id] = @Id";

        private const string SET_PROPERTIES = ", [ProtocolProperties] = @ProtocolProperties";

        private const string SET_AUDIT = ", [ModifiedAt] = @ModifiedAt, [ModifiedBy] = @ModifiedBy, [ModifiedFrom] = @ModifiedFrom";

        private const string VERSION_CONDITION = " AND {0} = @Version";

        private const string COUNT = "SELECT COUNT(*) FROM [Favorites] WHERE [Id] = @Id";

        private const string SELECT_VERSION = "SELECT {0} FROM [Favorites] WHERE [Id] = @Id";

        private Groups groups;

        private StoredCredentials credentials;

        /// <summary>
        /// cant be set in constructor, because the constructor is used by EF when loading the entities
        /// </summary>
        private bool isNewlyCreated;

        internal FavoriteDetails Details { get; private set; }

        /// <summary>
        /// Should be never null to prevent access violations
        /// </summary>
        private ProtocolOptions protocolProperties;

        // for backward compatibility with the file persistence only
        private Guid guid;

        internal Guid Guid
        {
            get
            {
                if (this.guid == Guid.Empty)
                    this.guid = GuidConverter.ToGuid(this.Id);

                return this.guid;
            }
        }

        Guid IFavorite.Id
        {
            get { return this.Guid; }
        }

        IBeforeConnectExecuteOptions IFavorite.ExecuteBeforeConnect
        {
            get
            {
                this.Details.Load();
                return this.Details.ExecuteBeforeConnect;
            }
        }

        IDisplayOptions IFavorite.Display
        {
            get
            {
                this.Details.Load();
                return this.Details.Display;
            }
        }

        ISecurityOptions IFavorite.Security
        {
            get
            {
                return this.GetSecurity();
            }
        }

        private DbSecurityOptions GetSecurity()
        {
            this.Details.Load();
            // returns null, if the favorite details loading failed.
            // the same for all other detail properties
            return this.Details.Security;
        }

        List<IGroup> IFavorite.Groups
        {
            get { return GetInvariantGroups(); }
        }

        /// <summary>
        /// Gets or sets the protocol specific container. This isn't a part of an entity,
        /// because we are using lazy loading of this property and we don't want to cache
        /// its xml persisted content.
        /// </summary>
        public ProtocolOptions ProtocolProperties
        {
            get
            {
                this.Details.LoadProtocolProperties();
                return this.protocolProperties;
            }
        }

        /// <summary>
        /// Gets empty string. Set loads the image from file and updates the icon reference in database.
        /// The string get/set image file path to import/export favorite icon isn't supported in database persistence.
        /// </summary>
        public string ToolBarIconFile
        {
            get
            {
                return string.Empty;
            }
            set
            {
            }
        }

        // because of the disposable image, favorite should implement IDisposable
        private Image toolBarIcon;

        public Image ToolBarIconImage
        {
            get
            {
                return this.toolBarIcon;
            }
            set
            {
                this.toolBarIcon = value;
            }
        }

        public string GroupNames
        {
            get
            {
                List<IGroup> loadedGroups = GetInvariantGroups();
                return Favorite.GroupsListToString(loadedGroups);
            }
        }

        private int id;

        public int Id
        {
            get
            {
                return this.id;
            }
            set
            {
                this.id = value;
                this.guid = GuidConverter.ToGuid(value); 
            }
        }

        private string protocol;

        public string Protocol
        {
            get { return this.protocol; }
            set
            {
                this.protocol = value;
            }
        }

        /// <summary>
        /// Initializes new instance of a favorite and sets its properties to default values,
        /// which aren't defined by database.
        /// </summary>
        public DbFavorite()
        {
            this.Port = KnownConnectionConstants.RDPPort;
            this.ChangeProtocol(KnownConnectionConstants.RDP, new EmptyOptions());
            this.Details = new FavoriteDetails(this);
        }

        internal void MarkAsNewlyCreated()
        {
            this.isNewlyCreated = true;
            this.Details.LoadFieldsFromReferences();
        }

        IFavorite IFavorite.Copy()
        {
            DbFavorite copy = Factory.CreateFavorite(this.groups, this.credentials, this.Details.Dispatcher);
            copy.UpdateFrom(this);
            return copy;
        }

        void IFavorite.UpdateFrom(IFavorite source)
        {
            var sourceFavorite = source as DbFavorite;
            if (sourceFavorite == null)
                return;
            this.UpdateFrom(sourceFavorite);
        }

        private void UpdateFrom(DbFavorite source)
        {
            // force load first to fill the content, otherwise we don't have to able to copy
            this.Details.Load();
            source.Details.Load();
            // force the protocol to be loaded, in case the source wasnt accessed yet.
            source.Details.LoadProtocolProperties();

            this.DesktopShare = source.DesktopShare;
            // we cant copy the fields, because they are also dependent on the favorite Id
            this.Details.UpdateFrom(source.Details);
            this.Name = source.Name;
            this.NewWindow = source.NewWindow;
            this.Notes = source.Notes;
            this.Port = source.Port;
            this.ServerName = source.ServerName;
            this.IsPrivate = source.IsPrivate;
            this.OwnerSid = source.OwnerSid;
            this.ToolBarIconImage = source.ToolBarIconImage;
            // protocolProperties don't have a favorite Id reference, so we can overwrite complete content
            ProtocolOptions sourceProperties = source.protocolProperties.Copy();
            this.ChangeProtocol(source.Protocol, sourceProperties);
            this.AssignStores(source.groups, source.credentials, source.Details.Dispatcher);
        }

        bool IStoreIdEquals<IFavorite>.StoreIdEquals(IFavorite oponent)
        {
            var oponentFavorite = oponent as DbFavorite;
            if (oponentFavorite == null)
                return false;

            return oponentFavorite.Id == this.Id;
        }

        public int GetStoreIdHash()
        {
            return this.Id.GetHashCode();
        }

        private List<IGroup> GetInvariantGroups()
        {
            // see also the Group.Favorites
            // prefer to select cached items, instead of selecting from database directly
            return this.groups.GetGroupsContainingFavorite(this.Id)
                .Cast<IGroup>()
                .ToList();
        }

        internal void AssignStores(Groups groups, StoredCredentials credentials, DataDispatcher dispatcher)
        {
            this.groups = groups;
            this.credentials = credentials;
            this.Details.Dispatcher = dispatcher;
        }

        /// <summary>
        /// Gets the database, where the favorite is stored.
        /// </summary>
        internal SqlDatabase Database
        {
            get { return this.groups.Database; }
        }

        internal AccessControl Access
        {
            get { return this.groups.Access; }
        }

        /// <summary>
        /// Inserts the favorite including all its details and assigns its new identifier.
        /// </summary>
        internal void InsertToDatabase(DbSession session)
        {
            bool audit = this.Database.SupportsAudit;
            bool access = this.Access.Enabled;
            string sql = string.Format(INSERT,
                (audit ? INSERT_AUDIT_COLUMNS : string.Empty) + (access ? INSERT_ACCESS_COLUMNS : string.Empty),
                (audit ? INSERT_AUDIT_VALUES : string.Empty) + (access ? INSERT_ACCESS_VALUES : string.Empty));
            this.Id = session.Insert(sql, this.ToParameters(true));
            this.Details.Save(session);
            this.isNewlyCreated = false;
        }

        /// <summary>
        /// Updates the favorite and its loaded details. Protocol properties are stored only,
        /// if they were loaded or changed. Returns false, if the favorite doesn't exist in database anymore.
        /// </summary>
        /// <param name="session">Opened session with transaction</param>
        /// <param name="checkVersion">True to update only the version known by this instance (optimistic locking).</param>
        /// <exception cref="ConcurrentUpdateException">Checked version was changed by someone else.</exception>
        internal bool UpdateInDatabase(DbSession session, bool checkVersion)
        {
            bool withProperties = this.Details.ProtocolPropertiesLoaded;
            bool versionChecked = checkVersion && this.Version.HasValue;
            string assignments = (withProperties ? SET_PROPERTIES : string.Empty) +
                                 (this.Access.Enabled ? SET_ACCESS : string.Empty) +
                                 this.AuditAndVersionAssignments(session);
            string condition = versionChecked ? string.Format(VERSION_CONDITION, session.Dialect.RowVersion("Version")) : string.Empty;
            string sql = string.Format(UPDATE, assignments, condition);

            if (session.Execute(sql, this.ToParameters(withProperties)) == 0)
            {
                if (versionChecked && this.ExistsInDatabase(session))
                    throw new ConcurrentUpdateException(this);

                return false;
            }

            this.Details.Save(session);
            return true;
        }

        /// <summary>
        /// Updates only the loaded details. The favorite row is touched to change its version,
        /// so other clients know about the change. Returns false, if the favorite doesn't exist in database anymore.
        /// </summary>
        internal bool UpdateDetailsInDatabase(DbSession session)
        {
            string sql = string.Format(TOUCH, this.AuditAndVersionAssignments(session));
            if (session.Execute(sql, this.ToParameters(false)) == 0)
                return false;

            this.Details.Save(session);
            return true;
        }

        private string AuditAndVersionAssignments(DbSession session)
        {
            string audit = this.Database.SupportsAudit ? SET_AUDIT : string.Empty;
            return audit + session.Dialect.TouchRowVersion("Version");
        }

        private bool ExistsInDatabase(DbSession session)
        {
            return session.ExecuteScalar<int>(COUNT, new { this.Id }) > 0;
        }

        /// <summary>
        /// Loads the version stamp changed by the database on each change of the favorite row.
        /// </summary>
        internal void LoadVersion(DbSession session)
        {
            string sql = string.Format(SELECT_VERSION, session.Dialect.SelectRowVersion("Version"));
            this.Version = session.QueryFirstOrDefault<long?>(sql, new { this.Id });
        }

        private object ToParameters(bool withProperties)
        {
            string properties = withProperties ? Serialize.SerializeXMLAsText(this.PropertiesToStore()) : null;

            return new
            {
                this.Id,
                this.Name,
                this.Protocol,
                this.Port,
                this.ServerName,
                this.NewWindow,
                this.DesktopShare,
                this.Notes,
                ProtocolProperties = properties,
                this.OwnerSid,
                this.IsPrivate,
                this.Version,
                ModifiedAt = Moment.Now,
                ModifiedBy = AuditInfo.UserName,
                ModifiedFrom = AuditInfo.MachineName
            };
        }

        /// <summary>
        /// Credentials in protocol options of private favorite (e.g. RD Gateway) are encrypted by its owner.
        /// </summary>
        private ProtocolOptions PropertiesToStore()
        {
            if (!this.IsPrivate || !this.Access.Enabled || !(this.protocolProperties is IContainsCredentials))
                return this.protocolProperties;

            ProtocolOptions copy = this.protocolProperties.Copy();
            SecurityOptions security = ((IContainsCredentials)copy).GetSecurity();
            if (security != null)
                this.Access.Protection.ToStored(security);

            return copy;
        }

        internal void ReleaseLoadedDetails()
        {
            this.Details.ReleaseLoadedDetails();
        }

        public override String ToString()
        {
            return Favorite.ToString(this);
        }
    }
}