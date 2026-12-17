using FreeSql.DataAnnotations;
using System;
using Xunit;
using Xunit.Abstractions;

namespace FreeSql.Tests.PostgreSQLExpression
{
    public class StringEndsWithTest
    {
        readonly ITestOutputHelper output;

        public StringEndsWithTest(ITestOutputHelper output)
        {
            this.output = output;
        }

        [Theory]
        [InlineData("abcd", "_abcd", false)]
        [InlineData("_abcd", "_abcd", true)]
        [InlineData("x_abcd", "_abcd", true)]
        [InlineData("_abcd_abcd", "_abcd", true)]
        [InlineData("x_abcd_tail", "_abcd", false)]
        [InlineData("abcd", "%abcd", false)]
        [InlineData("%abcd%abcd", "%abcd", true)]
        [InlineData("abcd", "[abcd", false)]
        [InlineData("[abcd[abcd", "[abcd", true)]
        [InlineData("abcd", "]abcd", false)]
        [InlineData("]abcd]abcd", "]abcd", true)]
        [InlineData("abcd", "*abcd", false)]
        [InlineData("*abcd*abcd", "*abcd", true)]
        [InlineData("_你好_你好", "_你好", true)]
        [InlineData("x'a%x'a%", "x'a%", true)]
        [InlineData("ABCD", "_abcd", false)]
        [InlineData("x_ABCD", "_abcd", false)]
        [InlineData("", "_", false)]
        [InlineData(null, "_abcd", false)]
        [InlineData("abcdabcd", "abcd", true)]
        [InlineData("abcd_tail", "abcd", false)]
        [InlineData("abcd", "", true)]
        [InlineData("abcd", null, false)]
        [InlineData(null, null, true)]
        public void EndsWithMatchesTheLiteralSuffix(string title, string suffix, bool expected)
        {
            var fsql = g.pgsql;
            var row = new LiteralSuffix { Id = Guid.NewGuid(), Title = title };
            fsql.Insert(row).ExecuteAffrows();
            try
            {
                var query = fsql.Select<LiteralSuffix>()
                    .Where(a => a.Id == row.Id)
                    .Where(a => a.Title.EndsWith(suffix));
                output.WriteLine(query.ToSql());
                var actual = query.Any();
                output.WriteLine("Title={0}; suffix={1}; expected={2}; actual={3}", title, suffix, expected, actual);
                Assert.Equal(expected, actual);
                if (title != null && suffix != null)
                {
                    Assert.Equal(!expected, fsql.Select<LiteralSuffix>()
                        .Where(a => a.Id == row.Id && !a.Title.EndsWith(suffix)).Any());
                    Assert.Equal(title.StartsWith(suffix, StringComparison.Ordinal), fsql.Select<LiteralSuffix>()
                        .Where(a => a.Id == row.Id && a.Title.StartsWith(suffix)).Any());
                    Assert.Equal(title.Contains(suffix), fsql.Select<LiteralSuffix>()
                        .Where(a => a.Id == row.Id && a.Title.Contains(suffix)).Any());
                }
            }
            finally
            {
                fsql.Delete<LiteralSuffix>().Where(a => a.Id == row.Id).ExecuteAffrows();
            }
        }

        class LiteralSuffix
        {
            public Guid Id { get; set; }
            public string Title { get; set; }
        }
    }
}
