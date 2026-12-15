using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Terminals.Data.Sql;

namespace Tests.Persistence
{
    [TestClass]
    public class DbDialectsTests
    {
        private readonly DbDialects dialects = new DbDialects();

        [TestMethod]
        public void EmptyId_Find_ReturnsSqlServer()
        {
            IDbDialect found = this.dialects.Find(string.Empty);
            Assert.IsInstanceOfType(found, typeof(SqlServerDialect), "Configurations without provider have to use MS SQL Server.");
        }

        [TestMethod]
        public void NullId_Find_ReturnsSqlServer()
        {
            IDbDialect found = this.dialects.Find(null);
            Assert.IsInstanceOfType(found, typeof(SqlServerDialect), "Configurations without provider have to use MS SQL Server.");
        }

        [TestMethod]
        public void DifferentCaseId_Find_ReturnsDialect()
        {
            IDbDialect found = this.dialects.Find("sqlserver");
            Assert.IsInstanceOfType(found, typeof(SqlServerDialect), "Dialect identifier has to be case insensitive.");
        }

        [TestMethod]
        public void UnknownId_Find_ReturnsNull()
        {
            IDbDialect found = this.dialects.Find("UnknownDatabase");
            Assert.IsNull(found, "Unknown dialect can't be resolved.");
        }

        [TestMethod]
        public void All_StartsWithDefault()
        {
            Assert.AreSame(this.dialects.Default, this.dialects.All.First(), "Default dialect has to be offered first.");
        }

        [TestMethod]
        public void AllDialects_HaveUniqueIds()
        {
            int uniqueIds = this.dialects.All.Select(dialect => dialect.Id.ToLowerInvariant()).Distinct().Count();
            Assert.AreEqual(this.dialects.All.Count(), uniqueIds, "Dialect identifiers have to be unique.");
        }
    }
}
