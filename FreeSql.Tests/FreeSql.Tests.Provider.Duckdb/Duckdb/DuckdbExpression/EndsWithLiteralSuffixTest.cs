using FreeSql.DataAnnotations;
using System;
using Xunit;

namespace FreeSql.Tests.DuckdbExpression
{
    public class EndsWithLiteralSuffixTest
    {
        // expected == null: the title is NULL, so neither EndsWith nor its negation matches the row
        [Theory]
        [InlineData("abcd", "_abcd", false)]
        [InlineData("_abcd_abcd", "_abcd", true)]
        [InlineData("x_abcd_tail", "_abcd", false)]
        [InlineData("%abcd%abcd", "%abcd", true)]
        [InlineData("x_abcd ", "_abcd ", true)]
        [InlineData("x_abcd", "_abcd ", false)]
        [InlineData("abcd", "", true)]
        [InlineData("x'a%x'a%", "x'a%", true)]
        [InlineData("_你好_你好", "_你好", true)]
        [InlineData("你好", "_你好", false)]
        [InlineData(null, "_abcd", null)]
        public void MatchesOnlyTheLiteralSuffix(string title, string suffix, bool? expected)
        {
            var fsql = g.duckdb;
            var id = Guid.NewGuid();
            fsql.Insert(new DuckdbLiteralSuffix { Id = id, Title = title, Suffix = suffix }).ExecuteAffrows();
            try
            {
                ISelect<DuckdbLiteralSuffix> Row() => fsql.Select<DuckdbLiteralSuffix>().Where(a => a.Id == id);
                Assert.Equal(expected == true, Row().Where(a => a.Title.EndsWith(suffix)).Any());
                Assert.Equal(expected == false, Row().Where(a => !a.Title.EndsWith(suffix)).Any());
                // the "_" in the column name selects the literal comparison, not LIKE
                Assert.Equal(expected == true, Row().Where(a => a.Title.EndsWith(a.Suffix)).Any());
                Assert.Equal(expected == false, Row().Where(a => !a.Title.EndsWith(a.Suffix)).Any());
            }
            finally
            {
                fsql.Delete<DuckdbLiteralSuffix>().Where(a => a.Id == id).ExecuteAffrows();
            }
        }

        class DuckdbLiteralSuffix
        {
            public Guid Id { get; set; }
            public string Title { get; set; }
            [Column(Name = "title_suffix")]
            public string Suffix { get; set; }
        }
    }
}
