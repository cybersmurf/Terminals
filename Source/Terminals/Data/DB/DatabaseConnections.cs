using System;
using Terminals.Configuration;
using Terminals.Data.Sql;
using Terminals.Security;

namespace Terminals.Data.DB
{
    internal static class DatabaseConnections
    {
        private static readonly Settings settings = Settings.Instance;

        private static readonly DbDialects dialects = new DbDialects();

        /// <summary>
        /// Gets the dialect configured in application settings.
        /// Falls back to default dialect, if the configured provider is unknown.
        /// </summary>
        internal static IDbDialect ConfiguredDialect
        {
            get { return dialects.Find(settings.DatabaseProvider) ?? dialects.Default; }
        }

        internal static bool TestConnection()
        {
            SqlDatabase database = CreateDatabase(settings.ConnectionString);
            TestConnectionResult result = TestConnection(database, settings.DatabaseMasterPassword);
            return result.Successful;
        }

        /// <summary>
        /// Tries to execute simple command on database to ensure, that the connection works.
        /// </summary>
        /// <param name="database">Not null database to test</param>
        /// <param name="databasePassword">Not encrypted database password</param>
        /// <returns>True, if connection test was successful; otherwise false
        /// and string containing the error message</returns>
        internal static TestConnectionResult TestConnection(SqlDatabase database, string databasePassword)
        {
            try
            {
                var passwordIsValid = TestDatabasePassword(database, databasePassword);
                if (passwordIsValid)
                    return new TestConnectionResult();

                return new TestConnectionResult("Database password doesn't match.");
            }
            catch (Exception exception)
            {
                string message = exception.Message;
                if (exception.InnerException != null)
                    message = exception.InnerException.Message;
                return new TestConnectionResult(message);
            }
        }

        private static bool TestDatabasePassword(SqlDatabase database, string databasePassword)
        {
            string storedHash = TryGetMasterPasswordHash(database);
            return PasswordFunctions2.MasterPasswordIsValid(databasePassword, storedHash);
        }

        internal static string TryGetMasterPasswordHash(SqlDatabase database)
        {
            using (DbSession session = database.Open())
            {
                return DatabaseOptions.GetMasterPasswordHash(session);
            }
        }

        /// <summary>
        /// Creates database access using the dialect configured in application settings.
        /// </summary>
        internal static SqlDatabase CreateDatabase(string connectionString)
        {
            return CreateDatabase(ConfiguredDialect, connectionString);
        }

        internal static SqlDatabase CreateDatabase(IDbDialect dialect, string connectionString)
        {
            return new SqlDatabase(dialect, () => connectionString);
        }

        internal static TestConnectionResult ValidateDatabaseConnection(IDbDialect dialect, string connectionString,
            string databasePassword)
        {
            SqlDatabase database = CreateDatabase(dialect, connectionString);
            return TestConnection(database, databasePassword);
        }
    }
}
