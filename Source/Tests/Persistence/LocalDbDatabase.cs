using System;
#if NETFRAMEWORK
using System.Data.SqlClient;
#else
using Microsoft.Data.SqlClient;
#endif

namespace Tests.Persistence
{
    /// <summary>
    /// Creates and drops a database in SQL Server LocalDB, used to test schema creation.
    /// </summary>
    internal class LocalDbDatabase : IDisposable
    {
        private const string SERVER = @"(localdb)\MSSQLLocalDB";

        internal string Name { get; }

        internal string ConnectionString { get; }

        private LocalDbDatabase(string name)
        {
            this.Name = name;
            this.ConnectionString = CreateConnectionString(name);
        }

        /// <summary>
        /// Creates new empty database with unique name.
        /// </summary>
        internal static LocalDbDatabase CreateUnique(string namePrefix)
        {
            return Create(namePrefix + Guid.NewGuid().ToString("N"));
        }

        /// <summary>
        /// Creates new empty database, the database with the same name is dropped first.
        /// </summary>
        internal static LocalDbDatabase Create(string name)
        {
            var database = new LocalDbDatabase(name);
            database.Drop();
            ExecuteOnServer(string.Format("CREATE DATABASE [{0}]", name));
            return database;
        }

        internal void Drop()
        {
            SqlConnection.ClearAllPools();
            string command = string.Format(@"IF DB_ID('{0}') IS NOT NULL
                BEGIN
                    ALTER DATABASE [{0}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                    DROP DATABASE [{0}];
                END", this.Name);
            ExecuteOnServer(command);
        }

        public void Dispose()
        {
            this.Drop();
        }

        private static void ExecuteOnServer(string commandText)
        {
            using (var connection = new SqlConnection(CreateConnectionString("master")))
            using (SqlCommand command = connection.CreateCommand())
            {
                connection.Open();
                command.CommandText = commandText;
                command.ExecuteNonQuery();
            }
        }

        private static string CreateConnectionString(string database)
        {
            var builder = new SqlConnectionStringBuilder();
            builder.DataSource = SERVER;
            builder.InitialCatalog = database;
            builder.IntegratedSecurity = true;
            return builder.ToString();
        }
    }
}
