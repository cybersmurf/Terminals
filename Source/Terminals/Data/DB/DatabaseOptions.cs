using Terminals.Data.Sql;

namespace Terminals.Data.DB
{
    /// <summary>
    /// Access to the database wide values stored in Options table.
    /// </summary>
    internal static class DatabaseOptions
    {
        private const string SELECT_MASTER_PASSWORD_KEY =
            "SELECT [Value] FROM [Options] WHERE [PropertyName] = 'MasterPasswordKey'";

        private const string UPDATE_MASTER_PASSWORD_KEY =
            "UPDATE [Options] SET [Value] = @NewKey WHERE [PropertyName] = 'MasterPasswordKey'";

        /// <summary>
        /// Returns never null stored hash of the database master password.
        /// Empty string means, the database isn't protected by master password.
        /// </summary>
        internal static string GetMasterPasswordHash(DbSession session)
        {
            string obtained = session.QueryFirstOrDefault<string>(SELECT_MASTER_PASSWORD_KEY);
            return obtained ?? string.Empty;
        }

        internal static void UpdateMasterPasswordHash(DbSession session, string newMasterPasswordKey)
        {
            session.Execute(UPDATE_MASTER_PASSWORD_KEY, new { NewKey = newMasterPasswordKey });
        }
    }
}
