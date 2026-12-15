using System;
using System.Collections.Generic;

namespace Terminals.Data.Sql
{
    internal static class DbDialectExtensions
    {
        /// <summary>
        /// Lists user databases on the server like <see cref="IDbDialect.FindDatabases"/>,
        /// but returns empty collection, if the server isn't available.
        /// </summary>
        internal static List<string> TryFindDatabases(this IDbDialect dialect, string connectionString)
        {
            try
            {
                return dialect.FindDatabases(connectionString);
            }
            catch (Exception)
            {
                // don't log the exception, because some provider exceptions contain connection string information
                return new List<string>();
            }
        }
    }
}
