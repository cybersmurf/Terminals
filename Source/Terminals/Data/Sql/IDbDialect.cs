using System.Collections.Generic;
using System.Data.Common;
using System.Threading.Tasks;

namespace Terminals.Data.Sql
{
    /// <summary>
    /// Encapsulates everything specific to one database engine used as Terminals data store.
    /// The rest of the database persistence has to work only through this abstraction.
    /// </summary>
    internal interface IDbDialect
    {
        /// <summary>
        /// Gets the not localized unique identifier of the dialect stored in application settings.
        /// </summary>
        string Id { get; }

        /// <summary>
        /// Gets the name presented to the user.
        /// </summary>
        string DisplayName { get; }

        /// <summary>
        /// Gets the connection string offered to the user as an example, when no connection is configured yet.
        /// </summary>
        string DefaultConnectionString { get; }

        /// <summary>
        /// Gets the flag, if the dialect is able to search for servers in the network.
        /// </summary>
        bool SupportsServerDiscovery { get; }

        /// <summary>
        /// Creates new not opened connection.
        /// </summary>
        /// <param name="connectionString">Provider specific connection string</param>
        DbConnection CreateConnection(string connectionString);

        /// <summary>
        /// Creates provider specific connection string builder filled by the connection string.
        /// </summary>
        /// <param name="connectionString">Optional provider specific connection string</param>
        DbConnectionStringBuilder CreateConnectionStringBuilder(string connectionString);

        /// <summary>
        /// Searches the network for available servers. Returns never null collection of server names.
        /// If <see cref="SupportsServerDiscovery"/> is false, returns empty collection.
        /// </summary>
        Task<List<string>> FindServersAsync();

        /// <summary>
        /// Lists user databases available on the server identified by the connection string.
        /// System databases are excluded.
        /// </summary>
        /// <param name="connectionString">Connection string to the server, the database part is ignored.</param>
        /// <exception cref="DbException">The server isn't available.</exception>
        List<string> FindDatabases(string connectionString);
    }
}
