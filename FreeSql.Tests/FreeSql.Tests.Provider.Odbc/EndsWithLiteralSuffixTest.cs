using System;
using Xunit;

namespace FreeSql.Tests.Odbc
{
    public class EndsWithLiteralSuffixTest
    {
        // the connection never opens: only the generated SQL is checked
        static IFreeSql Create(DataType dataType) => new FreeSqlBuilder()
            .UseConnectionFactory(dataType, () => throw new InvalidOperationException("offline"))
            .Build();

        [Theory]
        [InlineData(DataType.OdbcSqlServer, "a.[Title] LIKE ('%'+replace(replace(replace(N'_abcd','[','[[]'),'%','[%]'),'_','[_]'))")]
        [InlineData(DataType.OdbcMySql, "(char_length(a.`Title`) >= char_length('_abcd') and right(a.`Title`, char_length('_abcd')) = '_abcd')")]
        [InlineData(DataType.OdbcOracle, "(length(a.\"Title\") >= length('_abcd') and instr(a.\"Title\", '_abcd', length(a.\"Title\")-length('_abcd')+1, 1) > 0)")]
        [InlineData(DataType.OdbcPostgreSQL, "right(a.\"Title\", char_length('_abcd')) = '_abcd'")]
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
    }
}
