using FreeSql.DataAnnotations;
using System;
using Xunit;

namespace FreeSql.Tests.DbContext2
{
    public class EndsWithLiteralSuffixTest : IDisposable
    {
        readonly IFreeSql fsql = g.CreateMemory();
        public void Dispose() => fsql.Dispose();

        // expected == null: the title or the suffix is NULL, so neither EndsWith nor its negation matches the row
        [Theory]
        [InlineData("abcd", "_abcd", false)]
        [InlineData("_abcd", "_abcd", true)]
        [InlineData("_abcd_abcd", "_abcd", true)]
        [InlineData("x_abcd_tail", "_abcd", false)]
        [InlineData("cd", "_abcd", false)]
        [InlineData("", "_abcd", false)]
        [InlineData("abcd", "%abcd", false)]
        [InlineData("%abcd%abcd", "%abcd", true)]
        [InlineData("abcd", "[abcd", false)]
        [InlineData("[abcd[abcd", "[abcd", true)]
        [InlineData("abcd", "]abcd", false)]
        [InlineData("]abcd]abcd", "]abcd", true)]
        [InlineData("abcd", "*abcd", false)]
        [InlineData("*abcd*abcd", "*abcd", true)]
        [InlineData("x_abcd ", "_abcd ", true)]
        [InlineData("x_abcd", "_abcd ", false)]
        [InlineData("x_abcd ", "_abcd", false)]
        [InlineData("abcd", "", true)]
        [InlineData("", "", true)]
        [InlineData("x'a%x'a%", "x'a%", true)]
        [InlineData("'a%", "x'a%", false)]
        [InlineData("_你好_你好", "_你好", true)]
        [InlineData("你好", "_你好", false)]
        [InlineData(null, "_abcd", null)]
        public void MatchesOnlyTheLiteralSuffix(string title, string suffix, bool? expected)
        {
            fsql.Insert(new LiteralSuffix { Title = title, Suffix = suffix }).ExecuteAffrows();

            foreach (var useParameter in new[] { false, true })
            {
                fsql.CodeFirst.IsGenerateCommandParameterWithLambda = useParameter;
                var match = fsql.Select<LiteralSuffix>().Where(a => a.Title.EndsWith(suffix));
                Assert.Equal(useParameter, match.ToSql().Contains("@exp_0"));
                Assert.Equal(expected == true, match.Any());
                Assert.Equal(expected == false, fsql.Select<LiteralSuffix>().Where(a => !a.Title.EndsWith(suffix)).Any());
            }

            // the "_" in the column name selects the literal comparison, not LIKE
            Assert.Equal(expected == true, fsql.Select<LiteralSuffix>().Where(a => a.Title.EndsWith(a.Suffix)).Any());
            Assert.Equal(expected == false, fsql.Select<LiteralSuffix>().Where(a => !a.Title.EndsWith(a.Suffix)).Any());
        }

        [Fact]
        public void NullColumnSuffixMatchesNothing()
        {
            fsql.Insert(new LiteralSuffix { Title = "abcd" }).ExecuteAffrows();
            Assert.False(fsql.Select<LiteralSuffix>().Where(a => a.Title.EndsWith(a.Suffix)).Any());
            Assert.False(fsql.Select<LiteralSuffix>().Where(a => !a.Title.EndsWith(a.Suffix)).Any());
        }

        class LiteralSuffix
        {
            [Column(IsIdentity = true)]
            public int Id { get; set; }
            public string Title { get; set; }
            [Column(Name = "title_suffix")]
            public string Suffix { get; set; }
        }
    }
}
