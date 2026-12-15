using System.Collections.Generic;
using Terminals.Data.DB;
using Terminals.Data.Sql;

namespace Tests.SqlPersisted
{
    /// <summary>
    /// Independent connection to the lab database. Used to check, if data reached the store.
    /// </summary>
    internal class TestDatabase
    {
        private readonly SqlDatabase database;

        internal TestDatabase(string connectionString)
        {
            this.database = new SqlDatabase(new SqlServerDialect(), () => connectionString);
        }

        internal int Count(string table)
        {
            return this.Scalar<int>(string.Format("SELECT COUNT(*) FROM [{0}]", table));
        }

        internal T Scalar<T>(string sql, object parameters = null)
        {
            using (DbSession session = this.database.Open())
            {
                return session.ExecuteScalar<T>(sql, parameters);
            }
        }

        internal List<T> Query<T>(string sql, object parameters = null)
        {
            using (DbSession session = this.database.Open())
            {
                return session.Query<T>(sql, parameters);
            }
        }

        internal int Execute(string sql, object parameters = null)
        {
            using (DbSession session = this.database.Open())
            {
                return session.Execute(sql, parameters);
            }
        }

        internal string GetProtocolPropertiesByFavorite(int favoriteId)
        {
            return this.Scalar<string>("SELECT [ProtocolProperties] FROM [Favorites] WHERE [Id] = @Id", new { Id = favoriteId });
        }

        internal void UpdateMasterPassword(string newMasterPasswordKey)
        {
            using (DbSession session = this.database.Open())
            {
                DatabaseOptions.UpdateMasterPasswordHash(session, newMasterPasswordKey);
            }
        }

        /// <summary>
        /// Returns stored group or null, if there is no group with required id.
        /// </summary>
        internal GroupRow FindGroup(int groupId)
        {
            List<GroupRow> found = this.Query<GroupRow>("SELECT [Id], [ParentId], [Name] FROM [Groups] WHERE [Id] = @Id",
                new { Id = groupId });
            return found.Count > 0 ? found[0] : null;
        }

        internal int CountChildGroups(int parentId)
        {
            return this.Scalar<int>("SELECT COUNT(*) FROM [Groups] WHERE [ParentId] = @ParentId", new { ParentId = parentId });
        }

        internal List<string> GetGroupNamesOfFavorite(int favoriteId)
        {
            return this.Query<string>(@"SELECT g.[Name] FROM [Groups] g
                INNER JOIN [FavoritesInGroup] fg ON fg.[GroupId] = g.[Id]
                WHERE fg.[FavoriteId] = @FavoriteId", new { FavoriteId = favoriteId });
        }

        /// <summary>
        /// One row of the Groups table.
        /// </summary>
        internal class GroupRow
        {
            public int Id { get; set; }

            public int? ParentId { get; set; }

            public string Name { get; set; }
        }
    }
}
