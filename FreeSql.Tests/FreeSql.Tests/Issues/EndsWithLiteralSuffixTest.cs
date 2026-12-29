using System;
using System.Data;
using System.Data.Common;
using Xunit;

namespace FreeSql.Tests.Issues
{
    public class EndsWithLiteralSuffixTest
    {
        // the connection never reaches a server: only the generated SQL is checked
        static IFreeSql Create(DataType dataType) => new FreeSqlBuilder()
            .UseConnectionFactory(dataType, () => new OfflineConnection())
            .Build();

        [Theory]
        [InlineData(DataType.SqlServer, "a.[Title] LIKE ('%'+replace(replace(replace(N'_abcd','[','[[]'),'%','[%]'),'_','[_]'))")]
        [InlineData(DataType.MySql, "(char_length(a.`Title`) >= char_length('_abcd') and right(a.`Title`, char_length('_abcd')) = '_abcd')")]
        [InlineData(DataType.Oracle, "(length(a.\"Title\") >= length('_abcd') and instr(a.\"Title\", '_abcd', length(a.\"Title\")-length('_abcd')+1, 1) > 0)")]
        [InlineData(DataType.Dameng, "(length(a.\"Title\") >= length('_abcd') and instr(a.\"Title\", '_abcd', length(a.\"Title\")-length('_abcd')+1, 1) > 0)")]
        [InlineData(DataType.KingbaseES, "right(a.\"Title\", char_length('_abcd')) = '_abcd'")]
        [InlineData(DataType.ShenTong, "(char_length(a.\"Title\") >= char_length('_abcd') and substr(a.\"Title\", char_length(a.\"Title\")-char_length('_abcd')+1) = '_abcd')")]
        [InlineData(DataType.Firebird, "(char_length(a.\"Title\") >= char_length('_abcd') and right(a.\"Title\", char_length('_abcd')) = '_abcd')")]
        [InlineData(DataType.MsAccess, "(len(a.[Title]) >= len('_abcd') and right(a.[Title], len('_abcd' & '')) = '_abcd')")]
        [InlineData(DataType.QuestDb, "strpos(right(a.\"Title\", length('_abcd')), '_abcd') = 1")]
        public void ComparesTheLiteralSuffix(DataType dataType, string expected)
        {
            using var fsql = Create(dataType);
            Assert.Contains($"WHERE ({expected})", fsql.Select<LiteralSuffix>().Where(a => a.Title.EndsWith("_abcd")).ToSql());
            Assert.Contains($"WHERE (not({expected}))", fsql.Select<LiteralSuffix>().Where(a => !a.Title.EndsWith("_abcd")).ToSql());
        }

        [Fact]
        public void NegatedGroupKeyKeepsTheLengthComparison()
        {
            using var fsql = Create(DataType.MySql);
            var sql = fsql.Select<LiteralSuffix>()
                .GroupBy(a => new { Match = a.Title.EndsWith("_abcd") })
                .Having(g => !g.Key.Match)
                .ToSql(g => g.Key.Match);
            Assert.DoesNotContain(">!=", sql);
            Assert.Contains("HAVING (case when (char_length(a.`Title`) >= char_length('_abcd') and right(a.`Title`, char_length('_abcd')) = '_abcd') then 1 else 0 end = 0)", sql);
        }

        class LiteralSuffix
        {
            public int Id { get; set; }
            public string Title { get; set; }
        }

        // FirebirdProvider opens a connection in its constructor to read the server version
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
