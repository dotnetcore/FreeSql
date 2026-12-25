using FreeSql.DataAnnotations;
using System;
using Xunit;

namespace FreeSql.Tests.Issues
{
    public class _2159
    {
        class Fsql1 { }
        class Fsql2 { }

        static IFreeSql<TMark> CreateSqlite<TMark>() => new FreeSqlBuilder()
            .UseConnectionString(DataType.Sqlite, "Data Source=:memory:")
            .UseAutoSyncStructure(true)
            .Build<TMark>();

        static void RemovePrefix(object sender, Aop.AuditDataReaderEventArgs e)
        {
            if (e.Property?.Name == "Secret" && e.Value is string s && s.StartsWith("enc:", StringComparison.Ordinal))
                e.Value = s.Substring(4);
        }

        [Fact]
        public void HandlerOfFirstInstance_IsNotUsedBySecond()
        {
            using var fsql1 = CreateSqlite<Fsql1>();
            using var fsql2 = CreateSqlite<Fsql2>();
            fsql1.Aop.AuditDataReader += RemovePrefix;
            fsql1.Insert(new First { Secret = "enc:1" }).ExecuteAffrows();
            fsql2.Insert(new First { Secret = "enc:1" }).ExecuteAffrows();

            Assert.Equal("1", fsql1.Select<First>().ToOne().Secret);
            Assert.Equal("enc:1", fsql2.Select<First>().ToOne().Secret);
        }

        [Fact]
        public void HandlerOfSecondInstance_IsUsed_WhenFirstHasNone()
        {
            using var fsql1 = CreateSqlite<Fsql1>();
            using var fsql2 = CreateSqlite<Fsql2>();
            fsql2.Aop.AuditDataReader += RemovePrefix;
            fsql1.Insert(new Second { Secret = "enc:1" }).ExecuteAffrows();
            fsql2.Insert(new Second { Secret = "enc:1" }).ExecuteAffrows();

            Assert.Equal("enc:1", fsql1.Select<Second>().ToOne().Secret);
            Assert.Equal("1", fsql2.Select<Second>().ToOne().Secret);
        }

        [Fact]
        public void Include_DoesNotUseHandlerOfOtherInstance()
        {
            using var fsql1 = CreateSqlite<Fsql1>();
            using var fsql2 = CreateSqlite<Fsql2>();
            fsql1.Aop.AuditDataReader += RemovePrefix;
            foreach (var fsql in new IFreeSql[] { fsql1, fsql2 })
            {
                var parentId = (int)fsql.Insert(new Parent { Secret = "enc:1" }).ExecuteIdentity();
                fsql.Insert(new Child { ParentId = parentId }).ExecuteAffrows();
            }

            Assert.Equal("1", fsql1.Select<Child>().Include(a => a.Parent).ToOne().Parent.Secret);
            Assert.Equal("enc:1", fsql2.Select<Child>().Include(a => a.Parent).ToOne().Parent.Secret);
        }

        [Fact]
        public void HandlerAddedAfterFirstQuery_TakesEffect()
        {
            using var fsql = CreateSqlite<Fsql1>();
            fsql.Insert(new Third { Secret = "enc:1" }).ExecuteAffrows();
            Assert.Equal("enc:1", fsql.Select<Third>().ToOne().Secret);

            fsql.Aop.AuditDataReader += RemovePrefix;
            Assert.Equal("1", fsql.Select<Third>().ToOne().Secret);
        }

        [Table(Name = "issues_2159_first")]
        class First
        {
            [Column(IsIdentity = true)]
            public int Id { get; set; }
            public string Secret { get; set; }
        }

        [Table(Name = "issues_2159_second")]
        class Second
        {
            [Column(IsIdentity = true)]
            public int Id { get; set; }
            public string Secret { get; set; }
        }

        [Table(Name = "issues_2159_third")]
        class Third
        {
            [Column(IsIdentity = true)]
            public int Id { get; set; }
            public string Secret { get; set; }
        }

        [Table(Name = "issues_2159_parent")]
        class Parent
        {
            [Column(IsIdentity = true)]
            public int Id { get; set; }
            public string Secret { get; set; }
        }

        [Table(Name = "issues_2159_child")]
        class Child
        {
            [Column(IsIdentity = true)]
            public int Id { get; set; }
            public int ParentId { get; set; }
            public Parent Parent { get; set; }
        }
    }
}
