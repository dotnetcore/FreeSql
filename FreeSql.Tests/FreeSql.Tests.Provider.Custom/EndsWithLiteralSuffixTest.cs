using System;
using System.Data;
using System.Data.Common;
using Xunit;

namespace FreeSql.Tests.Custom
{
    public class EndsWithLiteralSuffixTest
    {
        // the connection never reaches a server: only the generated SQL is checked
        static IFreeSql Create(DataType dataType) => new FreeSqlBuilder()
            .UseConnectionFactory(dataType, () => new OfflineConnection())
            .Build();

        [Theory]
        [InlineData(DataType.CustomSqlServer, "a.[Title] LIKE ('%'+replace(replace(replace(N'_abcd','[','[[]'),'%','[%]'),'_','[_]'))")]
        [InlineData(DataType.CustomMySql, "(char_length(a.`Title`) >= char_length('_abcd') and right(a.`Title`, char_length('_abcd')) = '_abcd')")]
        [InlineData(DataType.CustomOracle, "(length(a.\"Title\") >= length('_abcd') and instr(a.\"Title\", '_abcd', length(a.\"Title\")-length('_abcd')+1, 1) > 0)")]
        [InlineData(DataType.CustomPostgreSQL, "right(a.\"Title\", char_length('_abcd')) = '_abcd'")]
        public void ComparesTheLiteralSuffix(DataType dataType, string expected)
        {
            using var fsql = Create(dataType);
            Assert.Contains($"WHERE ({expected})", fsql.Select<LiteralSuffix>().Where(a => a.Title.EndsWith("_abcd")).ToSql());
            Assert.Contains($"WHERE (not({expected}))", fsql.Select<LiteralSuffix>().Where(a => !a.Title.EndsWith("_abcd")).ToSql());
        }

        class LiteralSuffix
        {
            public int Id { get; set; }
            public string Title { get; set; }
        }

        // CustomOracleProvider opens a connection in its constructor to read the user id
        class OfflineConnection : DbConnection
        {
            public override string ConnectionString { get; set; } = "User Id=offline";
            public override string Database => "offline";
            public override string DataSource => "offline";
            public override string ServerVersion => "1.0";
            public override ConnectionState State => ConnectionState.Closed;
            public override void ChangeDatabase(string databaseName) { }
            public override void Close() { }
            public override void Open() { }
            protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => throw new NotSupportedException();
            protected override DbCommand CreateDbCommand() => throw new NotSupportedException();
        }
    }
}
