using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Data;
using Terminals.Forms;

namespace Tests.UserInterface
{
    [TestClass]
    public class UpdateConflictDialogTests
    {
        [TestMethod]
        public void ChangedServer_CreateMessage_ListsAuthorAndStoredValue()
        {
            var mine = new Favorite { Name = "Server A", ServerName = "mine.local" };
            var conflict = new FavoriteUpdateConflict
            {
                Favorite = mine,
                Name = "Server A",
                Protocol = mine.Protocol,
                Port = mine.Port,
                ServerName = "theirs.local",
                ModifiedBy = @"DOMAIN\colleague",
                ModifiedFrom = "PC01",
                ModifiedAt = new DateTime(2026, 12, 15, 10, 0, 0, DateTimeKind.Utc)
            };

            string message = UpdateConflictDialog.CreateMessage(conflict);

            StringAssert.Contains(message, @"by DOMAIN\colleague on PC01");
            StringAssert.Contains(message, "Server: theirs.local (yours: mine.local)");
            Assert.IsFalse(message.Contains("Name:"), "Only different values have to be listed.");
        }

        [TestMethod]
        public void SameBasicValues_CreateMessage_ReportsOtherChanges()
        {
            var mine = new Favorite { Name = "Server A", ServerName = "same.local" };
            var conflict = new FavoriteUpdateConflict
            {
                Favorite = mine,
                Name = mine.Name,
                Protocol = mine.Protocol,
                Port = mine.Port,
                ServerName = mine.ServerName
            };

            string message = UpdateConflictDialog.CreateMessage(conflict);

            StringAssert.Contains(message, "Other properties were changed");
        }
    }
}
