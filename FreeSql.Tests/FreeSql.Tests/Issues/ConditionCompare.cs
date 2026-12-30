using FreeSql.DataAnnotations;
using System;
using System.Linq;
using System.Linq.Expressions;
using Xunit;

namespace FreeSql.Tests.Issues
{
    public class ConditionCompare
    {
        static readonly ConditionInvoice[] _items = new[]
        {
            new ConditionInvoice { Id = 1, IsPaid = true, PaidAt = new DateTime(2026, 12, 1), Status = "done" },
            new ConditionInvoice { Id = 2, IsPaid = true, PaidAt = null, Status = "open" },
            new ConditionInvoice { Id = 3, IsPaid = false, PaidAt = new DateTime(2026, 12, 1), Status = "done" },
            new ConditionInvoice { Id = 4, IsPaid = false, PaidAt = null, Status = "open" },
        };

        static void Fill()
        {
            g.sqlite.Delete<ConditionInvoice>().Where("1=1").ExecuteAffrows();
            g.sqlite.Insert(_items).ExecuteAffrows();
        }

        static void AssertSame(Expression<Func<ConditionInvoice, bool>> where)
        {
            var expected = _items.Where(where.Compile()).Select(a => a.Id).ToArray();
            var actual = g.sqlite.Select<ConditionInvoice>().Where(where).OrderBy(a => a.Id).ToList(a => a.Id).ToArray();
            Assert.Equal(expected, actual);
        }

        [Fact]
        public void BoolColumnAndCondition()
        {
            Fill();
            AssertSame(a => a.IsPaid == a.PaidAt.HasValue);
            AssertSame(a => a.IsPaid != a.PaidAt.HasValue);
            AssertSame(a => a.IsPaid == !a.PaidAt.HasValue);
            AssertSame(a => a.PaidAt.HasValue == a.IsPaid);
            AssertSame(a => a.IsPaid == (a.PaidAt != null));
            AssertSame(a => a.IsPaid != (a.Status == "done"));
            AssertSame(a => a.IsPaid == (a.Status != "done"));
            AssertSame(a => a.IsPaid == (a.Id > 1 && a.Id < 4));
            AssertSame(a => a.IsPaid == a.Status.StartsWith("do"));
            AssertSame(a => (a.Status == "done") == (a.Id > 2));
        }

        [Fact]
        public void DeleteMismatch()
        {
            Fill();
            var delete = g.sqlite.Delete<ConditionInvoice>().Where(a => a.IsPaid != a.PaidAt.HasValue);
            Assert.Equal("DELETE FROM \"issues_condition_invoice\" WHERE (\"IsPaid\" <> (\"PaidAt\" IS NOT NULL))", delete.ToSql());
            Assert.Equal(2, delete.ExecuteAffrows());
            Assert.Equal(new[] { 1, 4 }, g.sqlite.Select<ConditionInvoice>().OrderBy(a => a.Id).ToList(a => a.Id).ToArray());
        }

        [Fact]
        public void PlainConditionsKeepTheirSql()
        {
            var select = g.sqlite.Select<ConditionInvoice>();
            Assert.EndsWith("WHERE (a.\"PaidAt\" IS NOT NULL)", select.Where(a => a.PaidAt.HasValue == true).ToSql(a => a.Id));
            Assert.EndsWith("WHERE (a.\"IsPaid\" = 1)", g.sqlite.Select<ConditionInvoice>().Where(a => a.IsPaid == true).ToSql(a => a.Id));
        }

        [Table(Name = "issues_condition_invoice")]
        class ConditionInvoice
        {
            [Column(IsPrimary = true)]
            public int Id { get; set; }
            public bool IsPaid { get; set; }
            public DateTime? PaidAt { get; set; }
            public string Status { get; set; }
        }
    }
}
