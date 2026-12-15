using System.Collections.Generic;
using System.Data.Common;

namespace Terminals.Data.Sql
{
    /// <summary>
    /// Provider independent helpers to execute simple commands using plain ADO.NET.
    /// </summary>
    internal static class DbCommands
    {
        /// <summary>
        /// Executes the query on already opened connection and returns values of its first column.
        /// Null values are skipped.
        /// </summary>
        internal static List<string> ReadStrings(DbConnection connection, string query)
        {
            var values = new List<string>();
            using (DbCommand command = connection.CreateCommand())
            {
                command.CommandText = query;
                using (DbDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        if (!reader.IsDBNull(0))
                            values.Add(reader.GetString(0));
                    }
                }
            }

            return values;
        }
    }
}
