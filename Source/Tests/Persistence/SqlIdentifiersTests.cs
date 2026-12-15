using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Data.Sql;

namespace Tests.Persistence
{
    [TestClass]
    public class SqlIdentifiersTests
    {
        [TestMethod]
        public void BracketedIdentifiers_Requote_UsesRequiredQuotes()
        {
            string sql = SqlIdentifiers.Requote("SELECT [Id], [Name] FROM [Groups] WHERE [Id] = @Id", '"', '"');
            Assert.AreEqual("SELECT \"Id\", \"Name\" FROM \"Groups\" WHERE \"Id\" = @Id", sql);
        }

        [TestMethod]
        public void BracketsInLiteral_Requote_KeepsLiteralUntouched()
        {
            string sql = SqlIdentifiers.Requote("UPDATE [Options] SET [Value] = '[x] it''s [y]' WHERE [Id] = 1", '`', '`');
            Assert.AreEqual("UPDATE `Options` SET `Value` = '[x] it''s [y]' WHERE `Id` = 1", sql);
        }

        [TestMethod]
        public void NoIdentifiers_Requote_ReturnsSameCommand()
        {
            const string SQL = "SELECT 1";
            Assert.AreEqual(SQL, SqlIdentifiers.Requote(SQL, '"', '"'));
        }
    }
}
