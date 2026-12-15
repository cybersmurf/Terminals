using System.Text;

namespace Terminals.Data.Sql
{
    /// <summary>
    /// Helps dialects to translate SQL commands written with [bracket] quoted identifiers.
    /// </summary>
    internal static class SqlIdentifiers
    {
        /// <summary>
        /// Replaces the brackets around identifiers by required quotes.
        /// Brackets inside string literals ('...') are kept untouched.
        /// </summary>
        /// <param name="sql">Not null SQL command using [bracket] quoted identifiers</param>
        /// <param name="openingQuote">Character used instead of '['</param>
        /// <param name="closingQuote">Character used instead of ']'</param>
        internal static string Requote(string sql, char openingQuote, char closingQuote)
        {
            var result = new StringBuilder(sql.Length);
            bool inLiteral = false;

            foreach (char current in sql)
            {
                if (current == '\'')
                    inLiteral = !inLiteral; // escaped '' toggles twice, so the state is kept

                if (!inLiteral && current == '[')
                    result.Append(openingQuote);
                else if (!inLiteral && current == ']')
                    result.Append(closingQuote);
                else
                    result.Append(current);
            }

            return result.ToString();
        }
    }
}
