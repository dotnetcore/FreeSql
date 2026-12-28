using FreeSql;
using System;
using Xunit;

namespace FreeSql.Tests.Extensions
{
    // SqlExt.DateAdd 只生成 SQL，不连库，所以全部用 ToSql 断言
    public class SqlExtDateAddTest
    {
        class DaEntity
        {
            public int Id { get; set; }
            public DateTime BillDate { get; set; }
        }

        static string Sql(DataType dataType, Type providerType, string connStr, Func<IFreeSql, string> build)
        {
            using (var fsql = new FreeSqlBuilder()
                .UseConnectionString(dataType, connStr, providerType)
                .UseNoneCommandParameter(true)
                .Build())
                return build(fsql);
        }

        static string Sql(DataType dataType, string connStr, Func<IFreeSql, string> build)
        {
            var providerType = dataType == DataType.SqlServer ? typeof(FreeSql.SqlServer.SqlServerProvider<>)
                : dataType == DataType.MySql ? typeof(FreeSql.MySql.MySqlProvider<>)
                : dataType == DataType.PostgreSQL ? typeof(FreeSql.PostgreSQL.PostgreSQLProvider<>)
                : dataType == DataType.Oracle ? typeof(FreeSql.Oracle.OracleProvider<>)
                : typeof(FreeSql.Sqlite.SqliteProvider<>);
            return Sql(dataType, providerType, connStr, build);
        }

        static string ConnStr(DataType dataType)
        {
            switch (dataType)
            {
                case DataType.SqlServer: return "Data Source=127.0.0.1;Port=1;Initial Catalog=t;User ID=x;Password=x";
                case DataType.MySql: return "Data Source=127.0.0.1;Port=1;User ID=root;Password=x;Initial Catalog=t";
                case DataType.PostgreSQL: return "Host=127.0.0.1;Port=1;Username=x;Password=x;Database=t";
                case DataType.Oracle: return "User Id=x;Password=x;Data Source=127.0.0.1:1/t";
                default: return "Data Source=:memory:";
            }
        }

        static string Window(DataType dataType) =>
            Sql(dataType, ConnStr(dataType), fsql => fsql.Select<DaEntity>()
                .Where(a => a.BillDate > SqlExt.DateAdd("month", -2, DateTime.Now)).ToSql());

        [Fact]
        public void SqlServer_DateTimeNow_MinusTwoMonths()
        {
            // 关键点：DateTime.Now 作为参数传进来仍然解析成 getdate()，加减留给数据库执行
            Assert.Contains("DATEADD(month, -2, getdate())", Window(DataType.SqlServer));
        }

        [Fact]
        public void MySql_Interval()
        {
            Assert.Contains("DATE_ADD(now(), INTERVAL -2 MONTH)", Window(DataType.MySql));
        }

        [Fact]
        public void PostgreSQL_IntervalMultiply()
        {
            Assert.Contains("(-2) * INTERVAL '1 MONTH'", Window(DataType.PostgreSQL));
        }

        [Fact]
        public void Oracle_NumericInterval()
        {
            Assert.Contains("NUMTOYMINTERVAL(-2, 'MONTH')", Window(DataType.Oracle));
        }

        [Fact]
        public void Sqlite_Modifier()
        {
            Assert.Contains("'-2 months'", Window(DataType.Sqlite));
        }

        [Fact]
        public void Column_AsArgument()
        {
            var sql = Sql(DataType.SqlServer, ConnStr(DataType.SqlServer), fsql => fsql.Select<DaEntity>()
                .Where(a => SqlExt.DateAdd("day", 1, a.BillDate) < DateTime.Now).ToSql());
            Assert.Contains("DATEADD(day, 1, a.[BillDate])", sql);
        }

        [Fact]
        public void DatePartAlias_IsNormalized()
        {
            var sql = Sql(DataType.SqlServer, ConnStr(DataType.SqlServer), fsql => fsql.Select<DaEntity>()
                .Where(a => a.BillDate > SqlExt.DateAdd("mm", -2, DateTime.Now)).ToSql());
            Assert.Contains("DATEADD(month, -2, getdate())", sql);
        }

        [Fact]
        public void UnsupportedDatePart_Throws()
        {
            Assert.ThrowsAny<Exception>(() => Sql(DataType.SqlServer, ConnStr(DataType.SqlServer), fsql => fsql.Select<DaEntity>()
                .Where(a => a.BillDate > SqlExt.DateAdd("fortnight", 1, DateTime.Now)).ToSql()));
        }
    }
}
