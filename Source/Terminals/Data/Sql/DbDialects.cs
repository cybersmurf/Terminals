using System;
using System.Collections.Generic;
using System.Linq;

namespace Terminals.Data.Sql
{
    /// <summary>
    /// Registry of all supported database dialects.
    /// </summary>
    internal class DbDialects
    {
        private readonly List<IDbDialect> dialects;

        /// <summary>
        /// Gets the dialect used, when no provider is configured.
        /// Configurations created before more providers were supported don't contain the provider.
        /// </summary>
        internal IDbDialect Default { get; private set; }

        /// <summary>
        /// Gets all supported dialects, the default one is first.
        /// </summary>
        internal IEnumerable<IDbDialect> All
        {
            get { return this.dialects; }
        }

        internal DbDialects()
            : this(new SqlServerDialect(), new SqliteDialect(), new PostgreSqlDialect(), new MySqlDialect())
        {
        }

        internal DbDialects(IDbDialect defaultDialect, params IDbDialect[] otherDialects)
        {
            this.Default = defaultDialect;
            this.dialects = new List<IDbDialect> { defaultDialect };
            this.dialects.AddRange(otherDialects);
        }

        /// <summary>
        /// Finds the dialect by its identifier, case insensitive.
        /// Returns the <see cref="Default"/> dialect for empty identifier.
        /// Returns null, if the identifier is unknown.
        /// </summary>
        internal IDbDialect Find(string dialectId)
        {
            if (string.IsNullOrEmpty(dialectId))
                return this.Default;

            return this.dialects.FirstOrDefault(dialect =>
                string.Equals(dialect.Id, dialectId, StringComparison.OrdinalIgnoreCase));
        }
    }
}
