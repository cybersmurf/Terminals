using System;
using System.Collections;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using Terminals.Data.Sql;

namespace Terminals.Data.DB
{
    /// <summary>
    /// SQL database implementation of managing credentials
    /// </summary>
    internal class StoredCredentials : ICredentials
    {
        private const string SELECT_ALL =
            @"SELECT cb.[Id], cb.[EncryptedUserName], cb.[EncryptedDomain], cb.[EncryptedPassword], c.[Name]
              FROM [CredentialBase] cb INNER JOIN [Credentials] c ON c.[Id] = cb.[Id]";

        private const string INSERT_BASE =
            @"INSERT INTO [CredentialBase] ([EncryptedUserName], [EncryptedDomain], [EncryptedPassword])
              VALUES (@EncryptedUserName, @EncryptedDomain, @EncryptedPassword)";

        private const string INSERT_CREDENTIALS =
            "INSERT INTO [Credentials] ([Id], [Name]) VALUES (@Id, @Name)";

        private const string UPDATE_BASE =
            @"UPDATE [CredentialBase] SET [EncryptedUserName] = @EncryptedUserName,
              [EncryptedDomain] = @EncryptedDomain, [EncryptedPassword] = @EncryptedPassword
              WHERE [Id] = @Id";

        private const string UPDATE_CREDENTIALS =
            "UPDATE [Credentials] SET [Name] = @Name WHERE [Id] = @Id";

        private const string DELETE_CREDENTIALS = "DELETE FROM [Credentials] WHERE [Id] = @Id";

        private const string DELETE_BASE = "DELETE FROM [CredentialBase] WHERE [Id] = @Id";

        private readonly DataDispatcher dispatcher;

        private readonly SqlDatabase database;

        public event EventHandler CredentialsChanged;

        private readonly EntitiesCache<DbCredentialSet> cache = new EntitiesCache<DbCredentialSet>();

        private bool isLoaded;

        public StoredCredentials(DataDispatcher dispatcher, SqlDatabase database)
        {
            this.dispatcher = dispatcher;
            this.database = database;
        }

        ICredentialSet ICredentials.this[Guid id]
        {
            get
            {
                return this[id];
            }
        }

        internal DbCredentialSet this[Guid id]
        {
            get
            {
                this.EnsureCache();
                return this.cache.FirstOrDefault(candidate => candidate.Guid == id);
            }
        }

        internal DbCredentialSet this[int storeId]
        {
            get
            {
                this.EnsureCache();
                return this.cache.FirstOrDefault(candidate => candidate.Id == storeId);
            }
        }

        ICredentialSet ICredentials.this[string name]
        {
            get
            {
                this.EnsureCache();
                return this.cache.FirstOrDefault(candidate => candidate.Name
                   .Equals(name, StringComparison.CurrentCultureIgnoreCase));
            }
        }

        public void Add(ICredentialSet toAdd)
        {
            try // no concurrency here, because there are no dependences on other tables
            {
                this.TryAdd(toAdd);
            }
            catch (DbException exception)
            {
                this.dispatcher.ReportActionError(Add, toAdd, this, exception, "Unable to add credential to database");
            }
        }

        private void TryAdd(ICredentialSet toAdd)
        {
            var credentialToAdd = toAdd as DbCredentialSet;
            this.AddToDatabase(credentialToAdd);
            this.cache.Add(credentialToAdd);
        }

        private void AddToDatabase(DbCredentialSet credentialToAdd)
        {
            using (DbSession session = this.database.OpenTransaction())
            {
                int id = session.Insert(INSERT_BASE, ToBaseParameters(credentialToAdd));
                session.Execute(INSERT_CREDENTIALS, new { Id = id, credentialToAdd.Name });
                session.Commit();
                credentialToAdd.Id = id;
            }
        }

        private static object ToBaseParameters(DbCredentialSet credential)
        {
            return new
            {
                credential.Id,
                credential.EncryptedUserName,
                credential.EncryptedDomain,
                credential.EncryptedPassword
            };
        }

        public void Remove(ICredentialSet toRemove)
        {
            try
            {
                this.TryRemove(toRemove);
            }
            catch (DbException exception)
            {
                this.dispatcher.ReportActionError(Remove, toRemove, this, exception,
                                                  "Unable to remove credential from database.");
            }
        }

        private void TryRemove(ICredentialSet toRemove)
        {
            var credentailToRemove = toRemove as DbCredentialSet;
            // if already removed by someone else, it is enough to remove it from the cache
            this.DeleteFromDatabase(credentailToRemove);
            this.cache.Delete(credentailToRemove);
        }

        private void DeleteFromDatabase(DbCredentialSet credentailToRemove)
        {
            using (DbSession session = this.database.OpenTransaction())
            {
                var parameters = new { credentailToRemove.Id };
                session.Execute(DELETE_CREDENTIALS, parameters);
                session.Execute(DELETE_BASE, parameters);
                session.Commit();
            }
        }

        public void Update(ICredentialSet toUpdate)
        {
            try
            {
                this.TryUpdate(toUpdate);
            }
            catch (DbException exception)
            {
                this.dispatcher.ReportActionError(Update, toUpdate, this, exception, "Unable to update credential set.");
            }
        }

        private void TryUpdate(ICredentialSet toUpdate)
        {
            var credentialToUpdate = toUpdate as DbCredentialSet;
            bool updated = this.UpdateInDatabase(credentialToUpdate);

            if (updated)
                this.cache.Update(credentialToUpdate);
            else // item already removed by someone else
                this.cache.Delete(credentialToUpdate);
        }

        private bool UpdateInDatabase(DbCredentialSet credentialToUpdate)
        {
            using (DbSession session = this.database.OpenTransaction())
            {
                int updatedRows = session.Execute(UPDATE_BASE, ToBaseParameters(credentialToUpdate));
                if (updatedRows == 0)
                    return false;

                session.Execute(UPDATE_CREDENTIALS, new { credentialToUpdate.Id, credentialToUpdate.Name });
                session.Commit();
                return true;
            }
        }

        public void UpdatePasswordsByNewKeyMaterial(string newKeyMaterial)
        {
            this.RefreshCache();
        }

        private void EnsureCache()
        {
            if (this.isLoaded)
                return;

            this.ReloadCache();
            this.isLoaded = true;
        }

        internal void RefreshCache()
        {
            this.cache.Clear();
            this.ReloadCache();
            if (CredentialsChanged != null)
                CredentialsChanged(this, new EventArgs());
        }

        private void ReloadCache()
        {
            List<DbCredentialSet> loaded = LoadFromDatabase();
            this.cache.Add(loaded);
        }

        private List<DbCredentialSet> LoadFromDatabase()
        {
            try
            {
                return TryLoadFromDatabase();
            }
            catch (DbException exception)
            {
                return this.dispatcher.ReportFunctionError(LoadFromDatabase, this, exception,
                    "Unable to load credentials from database.");
            }
        }

        private List<DbCredentialSet> TryLoadFromDatabase()
        {
            using (DbSession session = this.database.Open())
            {
                return session.Query<DbCredentialSet>(SELECT_ALL);
            }
        }

        #region IEnumerable members

        public IEnumerator<ICredentialSet> GetEnumerator()
        {
            this.EnsureCache();
            return this.cache.GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        #endregion

        public override string ToString()
        {
            return string.Format("StoredCredentials:Cached={0}", this.cache.Count());
        }
    }
}
