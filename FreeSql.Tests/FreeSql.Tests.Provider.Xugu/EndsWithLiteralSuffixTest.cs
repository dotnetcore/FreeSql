using System;
using Xunit;

namespace FreeSql.Tests.Provider.Xugu
{
    public class EndsWithLiteralSuffixTest
    {
        // the connection never opens: only the generated SQL is checked
        static IFreeSql Create(DataType dataType) => new FreeSqlBuilder()
            .UseConnectionFactory(dataType, () => throw new InvalidOperationException("offline"))
            .Build();

        [Theory]
        [InlineData(DataType.Xugu, "(char_length(a.\"Title\") >= char_length('_abcd') and substr(a.\"Title\", char_length(a.\"Title\")-char_length('_abcd')+1) = '_abcd')")]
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
