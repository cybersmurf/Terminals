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

        private const string SELECT_PASSWORD_FORMAT =
            "SELECT [Value] FROM [Options] WHERE [PropertyName] = 'PasswordFormat'";

        private const string UPDATE_PASSWORD_FORMAT =
            "UPDATE [Options] SET [Value] = @Format WHERE [PropertyName] = 'PasswordFormat'";

        private const string INSERT_PASSWORD_FORMAT =
            "INSERT INTO [Options] ([PropertyName], [Value]) VALUES ('PasswordFormat', @Format)";

        /// <summary>
        /// Passwords encrypted by the database password without authentication, readable by all versions.
        /// </summary>
        internal const int LEGACY_PASSWORD_FORMAT = 1;

        /// <summary>
        /// Passwords encrypted by the database password are written in authenticated format,
        /// which can't be read by Terminals older than 5.0.
        /// </summary>
        internal const int AUTHENTICATED_PASSWORD_FORMAT = 2;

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

        /// <summary>
        /// Returns format of new passwords encrypted by the database password, missing value means the legacy format.
        /// </summary>
        internal static int GetPasswordFormat(DbSession session)
        {
            string obtained = session.QueryFirstOrDefault<string>(SELECT_PASSWORD_FORMAT);
            int format;
            if (int.TryParse(obtained, out format) && format > LEGACY_PASSWORD_FORMAT)
                return format;

            return LEGACY_PASSWORD_FORMAT;
        }

        internal static void UpdatePasswordFormat(DbSession session, int format)
        {
            var parameters = new { Format = format.ToString(System.Globalization.CultureInfo.InvariantCulture) };
            if (session.Execute(UPDATE_PASSWORD_FORMAT, parameters) == 0)
                session.Execute(INSERT_PASSWORD_FORMAT, parameters);
        }
    }
}
