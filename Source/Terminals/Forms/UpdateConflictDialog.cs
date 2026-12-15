using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;
using Terminals.Data;

namespace Terminals.Forms
{
    /// <summary>
    /// Asks the user, what to do, if the saved favorite was changed by someone else since it was loaded.
    /// </summary>
    internal static class UpdateConflictDialog
    {
        internal static void RegisterDataEventHandler(DataDispatcher dispatcher)
        {
            dispatcher.UpdateConflict += OnUpdateConflict;
        }

        private static void OnUpdateConflict(object sender, FavoriteUpdateConflict conflict)
        {
            string message = CreateMessage(conflict);
            DialogResult answer = MessageBox.Show(message, "Terminals - connection changed by someone else",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);

            conflict.Resolution = answer == DialogResult.Yes ? UpdateConflictResolution.Overwrite : UpdateConflictResolution.Discard;
        }

        internal static string CreateMessage(FavoriteUpdateConflict conflict)
        {
            var message = new StringBuilder();
            message.AppendFormat("The connection '{0}' was changed by someone else since you opened it", conflict.Favorite.Name);
            AppendAuthor(message, conflict);
            message.AppendLine(".");
            message.AppendLine();

            List<string> differences = FindDifferences(conflict);
            if (differences.Count > 0)
            {
                message.AppendLine("Stored values different from yours:");
                differences.ForEach(difference => message.AppendLine(difference));
            }
            else
            {
                message.AppendLine("Other properties were changed (e.g. credentials, display or protocol options).");
            }

            message.AppendLine();
            message.AppendLine("Do you want to overwrite the stored connection by your changes?");
            message.AppendLine("Yes - save your changes, the other changes will be lost.");
            message.Append("No - discard your changes and load the stored connection.");
            return message.ToString();
        }

        private static void AppendAuthor(StringBuilder message, FavoriteUpdateConflict conflict)
        {
            if (!string.IsNullOrEmpty(conflict.ModifiedBy))
                message.AppendFormat(" by {0}", conflict.ModifiedBy);

            if (!string.IsNullOrEmpty(conflict.ModifiedFrom))
                message.AppendFormat(" on {0}", conflict.ModifiedFrom);

            if (conflict.ModifiedAt.HasValue)
                message.AppendFormat(" at {0:g}", conflict.ModifiedAt.Value.ToLocalTime());
        }

        private static List<string> FindDifferences(FavoriteUpdateConflict conflict)
        {
            IFavorite mine = conflict.Favorite;
            var differences = new List<string>();
            AddDifference(differences, "Name", mine.Name, conflict.Name);
            AddDifference(differences, "Protocol", mine.Protocol, conflict.Protocol);
            AddDifference(differences, "Server", mine.ServerName, conflict.ServerName);
            AddDifference(differences, "Port", mine.Port.ToString(), conflict.Port.ToString());
            AddDifference(differences, "Notes", mine.Notes, conflict.Notes);
            return differences;
        }

        private static void AddDifference(List<string> differences, string property, string mine, string stored)
        {
            if (!string.Equals(mine ?? string.Empty, stored ?? string.Empty, StringComparison.Ordinal))
                differences.Add(string.Format("  {0}: {1} (yours: {2})", property, stored, mine));
        }
    }
}
