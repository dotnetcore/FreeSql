using FreeSql.DataAnnotations;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using System.Text;
using System.Threading;
using System.Xml.Linq;
using static FreeSql.SqlExtExtensions;

internal static class FreeSqlInternalExpressionCallExtensions
{
    static ConcurrentDictionary<Type, bool> _dicTypeExistsExpressionCallAttribute = new ConcurrentDictionary<Type, bool>();
    public static bool IsExpressionCall(this MethodCallExpression node)
	{
		return node.Object == null && (
			_dicTypeExistsExpressionCallAttribute.GetOrAdd(node.Method.DeclaringType, dttp => dttp.GetCustomAttributes(typeof(ExpressionCallAttribute), true).Any()) ||
			node.Method.GetCustomAttributes(typeof(ExpressionCallAttribute), true).Any());
    }
}

[ExpressionCall]
public static class FreeSqlGlobalExpressionCallExtensions
{
	public static ThreadLocal<ExpressionCallContext> expContext = new ThreadLocal<ExpressionCallContext>();

	/// <summary>
	/// C#： that >= between &amp;&amp; that &lt;= and<para></para>
	/// SQL： that BETWEEN between AND and
	/// </summary>
	/// <param name="that"></param>
	/// <param name="between"></param>
	/// <param name="and"></param>
	/// <returns></returns>
	public static bool Between(this DateTime that, DateTime between, DateTime and)
	{
		if (expContext.IsValueCreated == false || expContext.Value == null || expContext.Value.ParsedContent == null)
			return that >= between && that <= and;
		var time1 = expContext.Value.RawExpression["between"].CanDynamicInvoke() ?
			expContext.Value.FormatSql(Expression.Lambda(expContext.Value.RawExpression["between"]).Compile().DynamicInvoke()) :
			expContext.Value.ParsedContent["between"];
		var time2 = expContext.Value.RawExpression["and"].CanDynamicInvoke() ?
			expContext.Value.FormatSql(Expression.Lambda(expContext.Value.RawExpression["and"]).Compile().DynamicInvoke()) :
			expContext.Value.ParsedContent["and"];
		expContext.Value.Result = $"{expContext.Value.ParsedContent["that"]} between {time1} and {time2}";
		return false;
	}

	/// <summary>
	/// 注意：这个方法和 Between 有细微区别<para></para>
	/// C#： that >= start &amp;&amp; that &lt; end<para></para>
	/// SQL： that >= start and that &lt; end
	/// </summary>
	/// <param name="that"></param>
	/// <param name="start"></param>
	/// <param name="end"></param>
	/// <returns></returns>
	public static bool BetweenEnd(this DateTime that, DateTime start, DateTime end)
	{
		if (expContext.IsValueCreated == false || expContext.Value == null || expContext.Value.ParsedContent == null)
			return that >= start && that < end;
		var time1 = expContext.Value.RawExpression["start"].CanDynamicInvoke() ?
			expContext.Value.FormatSql(Expression.Lambda(expContext.Value.RawExpression["start"]).Compile().DynamicInvoke()) :
			expContext.Value.ParsedContent["start"];
		var time2 = expContext.Value.RawExpression["end"].CanDynamicInvoke() ?
			expContext.Value.FormatSql(Expression.Lambda(expContext.Value.RawExpression["end"]).Compile().DynamicInvoke()) :
			expContext.Value.ParsedContent["end"];
		expContext.Value.Result = $"{expContext.Value.ParsedContent["that"]} >= {time1} and {expContext.Value.ParsedContent["that"]} < {time2}";
		return false;
    }

    #region IN 与 new[]{ 1,2,3 }.Contains(a.Id) 相同
    static Dictionary<string, string> pc => expContext.Value.ParsedContent;
    /// <summary>
    /// field IN (value1)
    /// </summary>
    public static bool In<T>(this T field, T value1)
    {
        if (expContext.Value == null) return object.Equals(field, value1);
        expContext.Value.Result = $"{pc["field"]} = {pc["value1"]}";
        return true;
    }
    /// <summary>
    /// field in (value1, value2)
    /// </summary>
    public static bool In<T>(this T field, T value1, T value2)
    {
        if (expContext.Value == null) return object.Equals(field, value1) || object.Equals(field, value2);
        expContext.Value.Result = $"{pc["field"]} IN ({pc["value1"]},{pc["value2"]})";
        return true;
    }
    /// <summary>
    /// field in (value1, value2, value3)
    /// </summary>
    public static bool In<T>(this T field, T value1, T value2, T value3)
    {
        if (expContext.Value == null) return object.Equals(field, value1) || object.Equals(field, value2) || object.Equals(field, value3);
        expContext.Value.Result = $"{pc["field"]} IN ({pc["value1"]},{pc["value2"]},{pc["value3"]})";
        return true;
    }
    /// <summary>
    /// field in (value1, value2, value3, value4)
    /// </summary>
    public static bool In<T>(this T field, T value1, T value2, T value3, T value4)
    {
        if (expContext.Value == null) return object.Equals(field, value1) || object.Equals(field, value2) || object.Equals(field, value3) || object.Equals(field, value4);
        expContext.Value.Result = $"{pc["field"]} IN ({pc["value1"]},{pc["value2"]},{pc["value3"]},{pc["value4"]})";
        return true;
    }
    /// <summary>
    /// field in (value1, value2, value3, value4, value5)
    /// </summary>
    public static bool In<T>(this T field, T value1, T value2, T value3, T value4, T value5)
    {
        if (expContext.Value == null) return object.Equals(field, value1) || object.Equals(field, value2) || object.Equals(field, value3) || object.Equals(field, value4) || object.Equals(field, value5);
        expContext.Value.Result = $"{pc["field"]} IN ({pc["value1"]},{pc["value2"]},{pc["value3"]},{pc["value4"]},{pc["value5"]})";
        return true;
    }
    /// <summary>
    /// field in (values)
    /// </summary>
    public static bool In<T>(this T field, T[] values)
    {
        if (expContext.Value == null) return values?.Contains(field) == true;
        expContext.Value.Result = $"{pc["field"]} IN {pc["values"]}";
        return true;
    }
    #endregion
}

namespace FreeSql
{
	/// <summary>
	/// SqlExt 是利用自定表达式函数解析功能，解析默认常用的SQL函数，欢迎 PR
	/// </summary>
	[ExpressionCall]
	public static class SqlExt
	{
		internal static ThreadLocal<ExpressionCallContext> expContext = new ThreadLocal<ExpressionCallContext>();

		//public static bool BitAnd<TEnum>(TEnum enum1, [RawValue] TEnum enum2)
		//{
		//    expContext.Value.Result = $"({expContext.Value.ParsedContent["enum1"]} & {Convert.ToInt32(enum2)}) = {Convert.ToInt32(enum2)}";
		//    return false;
		//}
		//public static bool BitOr<TEnum>(TEnum enum1, [RawValue] TEnum enum2)
		//{
		//    expContext.Value.Result = $"({expContext.Value.ParsedContent["enum1"]} | {Convert.ToInt32(enum2)}) = {Convert.ToInt32(enum2)}";
		//    return false;
		//}

		/// <summary>
		/// count(1)
		/// </summary>
		/// <returns></returns>
		public static int AggregateCount()
		{
            expContext.Value.Result = "count(1)";
			return 0;
        }
        /// <summary>
        /// count(column)<para></para>
		/// 或者<para></para>
		/// sum(case when column then 1 else 0 end)
        /// </summary>
        /// <typeparam name="T3"></typeparam>
        /// <param name="column"></param>
        /// <returns></returns>
        public static int AggregateCount<T3>(T3 column) {
			if (typeof(T3) == typeof(bool)) expContext.Value.Result = $"sum({expContext.Value.Utility.CommonUtils.IIF(expContext.Value.ParsedContent["column"], "1", "0")})";
            else expContext.Value.Result = $"count({expContext.Value.ParsedContent["column"]})";
			return 0;
        }
		/// <summary>
		/// sum(column)
		/// </summary>
		/// <typeparam name="T3"></typeparam>
		/// <param name="column"></param>
		/// <returns></returns>
		public static decimal AggregateSum<T3>(T3 column)
		{
            expContext.Value.Result = $"sum({expContext.Value.ParsedContent["column"]})";
            return 0;
        }
        /// <summary>
        /// avg(column)
        /// </summary>
        /// <typeparam name="T3"></typeparam>
        /// <param name="column"></param>
        /// <returns></returns>
        public static decimal AggregateAvg<T3>(T3 column)
		{
            expContext.Value.Result = $"avg({expContext.Value.ParsedContent["column"]})";
            return 0;
        }
        /// <summary>
        /// max(column)
        /// </summary>
        /// <typeparam name="T3"></typeparam>
        /// <param name="column"></param>
        /// <returns></returns>
        public static T3 AggregateMax<T3>(T3 column)
		{
            expContext.Value.Result = $"max({expContext.Value.ParsedContent["column"]})";
            return default;
        }
        /// <summary>
        /// min(column)
        /// </summary>
        /// <typeparam name="T3"></typeparam>
        /// <param name="column"></param>
        /// <returns></returns>
        public static T3 AggregateMin<T3>(T3 column)
		{
			expContext.Value.Result = $"min({expContext.Value.ParsedContent["column"]})";
			return default;
		}

        #region SqlServer/PostgreSQL over
        /// <summary>
        /// rank() over(order by ...)
        /// </summary>
        /// <returns></returns>
        public static ISqlOver<int> Rank() => Over<int>("rank()");
		/// <summary>
		/// dense_rank() over(order by ...)
		/// </summary>
		/// <returns></returns>
		public static ISqlOver<int> DenseRank() => Over<int>("dense_rank()");

        /// <summary>
        ///  ntile(5) over (order by ...)
        /// </summary>
        /// <returns></returns>
        public static ISqlOver<int> Ntile(int value) => Over<int>($"ntile({value})");

        /// <summary>
        /// count() over(order by ...)
        /// </summary>
        /// <returns></returns>
        public static ISqlOver<int> Count(object column) => Over<int>($"count({expContext.Value.ParsedContent["column"]})");
		/// <summary>
		/// sum(..) over(order by ...)
		/// </summary>
		/// <param name="column"></param>
		/// <returns></returns>
		public static ISqlOver<decimal> Sum(object column) => Over<decimal>($"sum({expContext.Value.ParsedContent["column"]})");
		/// <summary>
		/// avg(..) over(order by ...)
		/// </summary>
		/// <returns></returns>
		public static ISqlOver<decimal> Avg(object column) => Over<decimal>($"avg({expContext.Value.ParsedContent["column"]})");
		/// <summary>
		/// max(..) over(order by ...)
		/// </summary>
		/// <typeparam name="T"></typeparam>
		/// <param name="column"></param>
		/// <returns></returns>
		public static ISqlOver<T> Max<T>(T column) => Over<T>($"max({expContext.Value.ParsedContent["column"]})");
		/// <summary>
		/// min(..) over(order by ...)
		/// </summary>
		/// <typeparam name="T"></typeparam>
		/// <param name="column"></param>
		/// <returns></returns>
		public static ISqlOver<T> Min<T>(T column) => Over<T>($"min({expContext.Value.ParsedContent["column"]})");
		/// <summary>
		/// SqlServer row_number() over(order by ...)
		/// </summary>
		/// <returns></returns>
		public static ISqlOver<int> RowNumber() => Over<int>("row_number()");
		#endregion

		/// <summary>
		/// isnull、ifnull、coalesce、nvl
		/// </summary>
		/// <typeparam name="TValue"></typeparam>
		/// <param name="value"></param>
		/// <param name="defaultValue"></param>
		/// <returns></returns>
		public static TValue IsNull<TValue>(TValue value, TValue defaultValue)
		{
			expContext.Value.Result = expContext.Value._commonExp._common.IsNull(expContext.Value.ParsedContent["value"], expContext.Value.ParsedContent["defaultValue"]);
			return default(TValue);
		}

		/// <summary>
		/// count(distinct name)
		/// </summary>
		/// <typeparam name="T"></typeparam>
		/// <param name="column"></param>
		/// <returns></returns>
		public static int DistinctCount<T>(T column)
		{
			expContext.Value.Result = $"count(distinct {expContext.Value.ParsedContent["column"]})";
			return 0;
		}
		
		/// <summary>
        /// 执行原生sql。如：<c>InternalRawSql&lt;int&gt;("Id*1")</c>
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="sql"></param>
        /// <returns></returns>
        public static T InternalRawSql<T>([RawValue] string sql)
        {
            expContext.Value.Result = sql;
            return default;
        }

		/// <summary>
		/// 注意：使用者自己承担【注入风险】
		/// </summary>
		/// <param name="sql"></param>
		/// <returns></returns>
		static bool InternalRawSql([RawValue] string sql)
		{
			expContext.Value.Result = sql;
			return false;
		}
		static object InternalRawField([RawValue] string sql)
		{
			expContext.Value.Result = sql;
			return default;
		}

		#region 大小判断
		/// <summary>
		/// 大于 &gt;
		/// </summary>
		/// <returns></returns>
		public static bool GreaterThan<TValue>(TValue value1, TValue value2)
		{
			expContext.Value.Result = $"{expContext.Value.ParsedContent["value1"]} > {expContext.Value.ParsedContent["value2"]}";
			return false;
		}
		/// <summary>
		/// 大于或等于 &gt;=
		/// </summary>
		/// <returns></returns>
		public static bool GreaterThanOrEqual<TValue>(TValue value1, TValue value2)
		{
			expContext.Value.Result = $"{expContext.Value.ParsedContent["value1"]} >= {expContext.Value.ParsedContent["value2"]}";
			return false;
		}
		/// <summary>
		/// 小于 &lt;
		/// </summary>
		/// <returns></returns>
		public static bool LessThan<TValue>(TValue value1, TValue value2)
		{
			expContext.Value.Result = $"{expContext.Value.ParsedContent["value1"]} < {expContext.Value.ParsedContent["value2"]}";
			return false;
		}
		/// <summary>
		/// 小于或等于 &lt;=
		/// </summary>
		/// <returns></returns>
		public static bool LessThanOrEqual<TValue>(TValue value1, TValue value2)
		{
			expContext.Value.Result = $"{expContext.Value.ParsedContent["value1"]} <= {expContext.Value.ParsedContent["value2"]}";
			return false;
		}
		/// <summary>
		/// value1  IS  NULL
		/// </summary>
		/// <typeparam name="TValue"></typeparam>
		/// <param name="value1"></param>
		/// <returns></returns>
		public static bool EqualIsNull<TValue>(TValue value1)
		{
			expContext.Value.Result = $"{expContext.Value.ParsedContent["value1"]}  IS  NULL";
			return false;
		}
        #endregion

        #region 时间比较
        private static void InternalDateDiff(string datePart, string arg1Name, string arg2Name)
        {
            var up = expContext.Value;
            var dt1 = up.ParsedContent[arg1Name];
            var dt2 = up.ParsedContent[arg2Name];

            // 统一处理 datePart：部分数据库需要带单引号，部分不需要
            // 这里假设传入的 datePart 已经是符合 SQL Server 风格的关键字（如 year, month, day, hour 等）
            string part = datePart.Trim('\'', '"');

            switch (up.DataType)
            {
                case DataType.SqlServer:
                case DataType.Dameng:
                case DataType.Xugu:
                    up.Result = $"DATEDIFF({part}, {dt1}, {dt2})";
                    break;

                case DataType.MySql:
                case DataType.OdbcMySql:
                case DataType.CustomMySql:
                case DataType.GBase:
                    up.Result = $"TIMESTAMPDIFF({part.ToUpperInvariant()}, {dt1}, {dt2})";
                    break;

                case DataType.PostgreSQL:
                case DataType.OdbcPostgreSQL:
                case DataType.CustomPostgreSQL:
                case DataType.KingbaseES:
                case DataType.ShenTong:
                    if (part.ToLowerInvariant() == "day" || part.ToLowerInvariant() == "d")
                        up.Result = $"(DATE_PART('day', {dt2} - {dt1}))";
                    else if (part.ToLowerInvariant() == "second" || part.ToLowerInvariant() == "s")
                        up.Result = $"(EXTRACT(EPOCH FROM ({dt2} - {dt1})))";
                    else if (part.ToLowerInvariant() == "minute")
                        up.Result = $"(EXTRACT(EPOCH FROM ({dt2} - {dt1})) / 60)";
                    else if (part.ToLowerInvariant() == "hour")
                        up.Result = $"(EXTRACT(EPOCH FROM ({dt2} - {dt1})) / 3600)";
                    else if (part.ToLowerInvariant() == "month")
                        up.Result = $"(EXTRACT(YEAR FROM AGE({dt2}, {dt1})) * 12 + EXTRACT(MONTH FROM AGE({dt2}, {dt1})))";
                    else if (part.ToLowerInvariant() == "year")
                        up.Result = $"(EXTRACT(YEAR FROM AGE({dt2}, {dt1})))";
                    else
                        throw new NotImplementedException($"PostgreSQL 不支持 datePart: {part}");
                    break;

                case DataType.Oracle:
                case DataType.OdbcOracle:
                case DataType.CustomOracle:
                    if (part.ToLowerInvariant() == "day" || part.ToLowerInvariant() == "d")
                        up.Result = $"TRUNC(CAST({dt2} AS DATE) - CAST({dt1} AS DATE))";
                    else if (part.ToLowerInvariant() == "month")
                        up.Result = $"MONTHS_BETWEEN({dt2}, {dt1})";
                    else if (part.ToLowerInvariant() == "year")
                        up.Result = $"MONTHS_BETWEEN({dt2}, {dt1}) / 12";
                    else
                        up.Result = $"(CAST({dt2} AS DATE) - CAST({dt1} AS DATE)) * {(part.ToLowerInvariant() == "hour" ? 24 : part.ToLowerInvariant() == "minute" ? 1440 : 86400)}";
                    break;

                case DataType.Sqlite:
                    if (part.ToLowerInvariant() == "day" || part.ToLowerInvariant() == "d")
                        up.Result = $"(julianday({dt2}) - julianday({dt1}))";
                    else if (part.ToLowerInvariant() == "second")
                        up.Result = $"(julianday({dt2}) - julianday({dt1})) * 86400.0";
                    else
                        up.Result = $"CAST((strftime('%s', {dt2}) - strftime('%s', {dt1})) AS INTEGER)";
                    break;

                case DataType.ClickHouse:
                    up.Result = $"dateDiff('{part.ToLowerInvariant()}', {dt1}, {dt2})";
                    break;
                case DataType.DuckDB:
                    up.Result = $"date_diff('{part.ToLowerInvariant()}', {dt1}, {dt2})";
                    break;
                case DataType.Firebird:
                    up.Result = $"datediff({part} from {dt1} to {dt2})";
                    break;
                case DataType.TDengine:
                    up.Result = $"timediff({dt2}, {dt1})";
                    break;

                default:
                    throw new NotImplementedException($"暂不支持数据库类型: {up.DataType} 的 DateDiff 操作");
            }
        }
        /// <summary>
        /// 计算两个日期之间的差异
        /// 时间2 - 时间1
        /// </summary>
        /// <param name="datePart"></param>
        /// <param name="dateTimeOffset1"></param>
        /// <param name="dateTimeOffset2"></param>
        public static long DateDiff(string datePart, DateTimeOffset dateTimeOffset1, DateTimeOffset dateTimeOffset2)
		{
            InternalDateDiff(datePart, nameof(dateTimeOffset1), nameof(dateTimeOffset2));
            return 0;
        }
		/// <summary>
		/// 计算两个日期之间的差异
		/// 时间2 - 时间1
		/// </summary>
		/// <param name="datePart"></param>
		/// <param name="dateTime1">时间1</param>
		/// <param name="dateTime2">时间2</param>
		public static long DateDiff(string datePart, DateTime dateTime1, DateTime dateTime2)
		{
            InternalDateDiff(datePart, nameof(dateTime1), nameof(dateTime2));
            return 0;
        }

        /// <summary>
        /// 把 year/yy/yyyy、month/mm、day/dd 之类的别名统一成 year/quarter/month/week/day/hour/minute/second
        /// </summary>
        private static string NormalizeDatePart(string datePart)
        {
            switch (datePart.Trim('\'', '"', ' ', '[').TrimEnd(']').ToLowerInvariant())
            {
                case "year": case "yy": case "yyyy": case "y": return "year";
                case "quarter": case "qq": case "q": return "quarter";
                case "month": case "mm": case "m": return "month";
                case "week": case "wk": case "ww": case "w": return "week";
                case "day": case "dd": case "d": return "day";
                case "hour": case "hh": return "hour";
                case "minute": case "mi": case "n": return "minute";
                case "second": case "ss": case "s": return "second";
                default: throw new NotImplementedException($"不支持的 datePart: {datePart}，可用 year/quarter/month/week/day/hour/minute/second");
            }
        }
        private static void InternalDateAdd(string datePart, int amount, string amountName, string dateTimeName)
        {
            var up = expContext.Value;
            var dt = up.ParsedContent[dateTimeName];
            // amount 是常量就直接写数字（-2），是变量则用它的 SQL（@p_0），两种情况都不用在 C# 端算日期
            var amountSql = up.RawExpression[amountName].IsParameter() ? up.ParsedContent[amountName] : amount.ToString(CultureInfo.InvariantCulture);

            var part = NormalizeDatePart(datePart);
            var partUpper = part.ToUpperInvariant();

            switch (up.DataType)
            {
                case DataType.SqlServer:
                case DataType.Dameng:
                case DataType.Xugu:
                case DataType.Firebird:
                    // DATEADD(month, -2, getdate())
                    up.Result = $"DATEADD({part}, {amountSql}, {dt})";
                    break;

                case DataType.MySql:
                case DataType.OdbcMySql:
                case DataType.CustomMySql:
                case DataType.GBase:
                    // DATE_ADD(now(), INTERVAL -2 MONTH)
                    up.Result = $"DATE_ADD({dt}, INTERVAL {amountSql} {partUpper})";
                    break;

                case DataType.PostgreSQL:
                case DataType.OdbcPostgreSQL:
                case DataType.CustomPostgreSQL:
                case DataType.KingbaseES:
                case DataType.ShenTong:
                case DataType.DuckDB:
                    // current_timestamp + (-2) * INTERVAL '1 MONTH'
                    // 写成乘法而不是拼 INTERVAL '字符串'，是为了 amount 是参数时也能用
                    switch (part)
                    {
                        case "quarter": up.Result = $"({dt} + ({amountSql}) * INTERVAL '3 MONTH')"; break;
                        default: up.Result = $"({dt} + ({amountSql}) * INTERVAL '1 {partUpper}')"; break;
                    }
                    break;

                case DataType.Oracle:
                case DataType.OdbcOracle:
                case DataType.CustomOracle:
                    switch (part)
                    {
                        case "year": case "month":
                            up.Result = $"({dt} + NUMTOYMINTERVAL({amountSql}, '{partUpper}'))";
                            break;
                        case "quarter":
                            up.Result = $"({dt} + NUMTOYMINTERVAL(({amountSql}) * 3, 'MONTH'))";
                            break;
                        case "week":
                            up.Result = $"({dt} + NUMTODSINTERVAL(({amountSql}) * 7, 'DAY'))";
                            break;
                        default:
                            up.Result = $"({dt} + NUMTODSINTERVAL({amountSql}, '{partUpper}'))";
                            break;
                    }
                    break;

                case DataType.Sqlite:
                    // datetime(.., '-2 months')，modifier 必须是字符串，所以这里只能用常量的 amount
                    switch (part)
                    {
                        case "quarter": up.Result = $"datetime({dt}, '{amount * 3} months')"; break;
                        case "week": up.Result = $"datetime({dt}, '{amount * 7} days')"; break;
                        default: up.Result = $"datetime({dt}, '{amount} {part}s')"; break;
                    }
                    break;

                case DataType.ClickHouse:
                    // addMonths(.., -2)
                    string chFunc;
                    switch (part)
                    {
                        case "year": chFunc = "addYears"; break;
                        case "quarter": chFunc = "addQuarters"; break;
                        case "month": chFunc = "addMonths"; break;
                        case "week": chFunc = "addWeeks"; break;
                        case "day": chFunc = "addDays"; break;
                        case "hour": chFunc = "addHours"; break;
                        case "minute": chFunc = "addMinutes"; break;
                        default: chFunc = "addSeconds"; break;
                    }
                    up.Result = $"{chFunc}({dt}, {amountSql})";
                    break;

                default:
                    throw new NotImplementedException($"暂不支持数据库类型: {up.DataType} 的 DateAdd 操作");
            }
        }
        /// <summary>
        /// 日期加减：dateTime + amount 个 datePart<para></para>
        /// C#： SqlExt.DateAdd("month", -2, DateTime.Now)<para></para>
        /// SQL：DATEADD(month, -2, getdate())<para></para>
        /// 与 DateTime.Now.AddMonths(-2) 的区别：后者在 C# 端算成常量，本方法把运算留给数据库端执行
        /// </summary>
        /// <param name="datePart">year/quarter/month/week/day/hour/minute/second，可带引号</param>
        /// <param name="amount">加的数量，可为负数</param>
        /// <param name="dateTimeOffset"></param>
        public static DateTimeOffset DateAdd(string datePart, int amount, DateTimeOffset dateTimeOffset)
        {
            InternalDateAdd(datePart, amount, nameof(amount), nameof(dateTimeOffset));
            return DateTimeOffset.MinValue;
        }
        /// <summary>
        /// 日期加减：dateTime + amount 个 datePart<para></para>
        /// C#： SqlExt.DateAdd("month", -2, DateTime.Now)<para></para>
        /// SQL：DATEADD(month, -2, getdate())<para></para>
        /// 与 DateTime.Now.AddMonths(-2) 的区别：后者在 C# 端算成常量，本方法把运算留给数据库端执行
        /// </summary>
        /// <param name="datePart">year/quarter/month/week/day/hour/minute/second，可带引号</param>
        /// <param name="amount">加的数量，可为负数</param>
        /// <param name="dateTime"></param>
        public static DateTime DateAdd(string datePart, int amount, DateTime dateTime)
        {
            InternalDateAdd(datePart, amount, nameof(amount), nameof(dateTime));
            return DateTime.MinValue;
        }
        #endregion

        /// <summary>
        /// case when .. then .. end
        /// </summary>
        /// <returns></returns>
        public static ICaseWhenEnd Case() => SqlExtExtensions.Case();
		/// <summary>
		/// case when .. then .. end
		/// </summary>
		/// <typeparam name="TInput"></typeparam>
		/// <typeparam name="TOutput"></typeparam>
		/// <param name="input"></param>
		/// <param name="dict"></param>
		/// <returns></returns>
		public static TOutput CaseDict<TInput, TOutput>(TInput input, [RawValue] Dictionary<TInput, TOutput> dict)
		{
			var ec = expContext.Value;
			var sb = new StringBuilder();
			sb.Append("case");
			foreach (var kv in dict)
				sb.Append(" when ").Append(ec.ParsedContent["input"]).Append(" = ").Append(ec.FormatSql(kv.Key))
					.Append(" then ").Append(ec.FormatSql(kv.Value));
			sb.Append(" end");
			ec.Result = sb.ToString();
			return default;
		}
		/// <summary>
		/// MySql group_concat(distinct .. order by .. separator ..)
		/// </summary>
		/// <param name="column"></param>
		/// <returns></returns>
		public static IGroupConcat GroupConcat(object column) => SqlExtExtensions.GroupConcat(column);
		/// <summary>
		/// MySql find_in_set(str, strlist)
		/// </summary>
		/// <typeparam name="TValue"></typeparam>
		/// <param name="str"></param>
		/// <param name="strlist"></param>
		/// <returns></returns>
		public static int FindInSet<TValue>(TValue str, string strlist)
		{
			expContext.Value.Result = $"find_in_set({expContext.Value.ParsedContent["str"]}, {expContext.Value.ParsedContent["strlist"]})";
			return 0;
		}

		/// <summary>
		/// PostgreSQL string_agg(.., ..)
		/// </summary>
		/// <param name="column"></param>
		/// <param name="delimiter"></param>
		/// <returns></returns>
		public static string StringAgg(object column, object delimiter)
		{
			expContext.Value.Result = $"string_agg({expContext.Value.ParsedContent["column"]}, {expContext.Value.ParsedContent["delimiter"]})";
			return "";
		}
	}

	[ExpressionCall]
	public static class SqlExtExtensions //这个类存在的意义，是不想使用者方法名污染
	{
		static ThreadLocal<ExpressionCallContext> expContextSelf = new ThreadLocal<ExpressionCallContext>();
		static ExpressionCallContext expContext => expContextSelf.Value ?? SqlExt.expContext.Value;
		internal static ThreadLocal<List<ExpSbInfo>> expSb = new ThreadLocal<List<ExpSbInfo>>();
		internal static ExpSbInfo expSbLast => expSb.Value.Last();
		internal class ExpSbInfo
		{
			public StringBuilder Sb { get; } = new StringBuilder();
			public bool IsOver = false;
			public bool IsOrderBy = false;
			public bool IsDistinct = false;
		}

		#region .. over([partition by ..] order by ...)
		internal static ISqlOver<TValue> Over<TValue>(string sqlFunc)
		{
			if (expSb.Value == null) expSb.Value = new List<ExpSbInfo>();
			expSb.Value.Add(new ExpSbInfo());
			expSbLast.Sb.Append(sqlFunc);
			return null;
		}
		public static ISqlOver<TValue> Over<TValue>(this ISqlOver<TValue> that)
		{
			expSbLast.Sb.Append(" over(");
			expSbLast.IsOver = true;
			return that;
		}
		public static ISqlOver<TValue> PartitionBy<TValue>(this ISqlOver<TValue> that, object column)
		{
			var sb = expSbLast.Sb;
			sb.Append(" partition by ");
			var exp = expContext.RawExpression["column"];
			if (exp.NodeType == ExpressionType.New)
			{
				var expNew = exp as NewExpression;
				for (var a = 0; a < expNew.Arguments.Count; a++)
				{
					if (a > 0) sb.Append(",");
					sb.Append(expContext.Utility.ParseExpression(expNew.Arguments[a]));
				}
			}
			else
				sb.Append(expContext.ParsedContent["column"]);
			return that;
		}
		public static ISqlOver<TValue> OrderBy<TValue>(this ISqlOver<TValue> that, object column) => OrderByPriv(that, false);
		public static ISqlOver<TValue> OrderByDescending<TValue>(this ISqlOver<TValue> that, object column) => OrderByPriv(that, true);
		static ISqlOver<TValue> OrderByPriv<TValue>(this ISqlOver<TValue> that, bool isDesc)
		{
			var sb = expSbLast.Sb;
			if (expSbLast.IsOrderBy == false)
			{
				sb.Append(" order by ");
				expSbLast.IsOrderBy = true;
			}
			var exp = expContext.RawExpression["column"];
			if (exp.NodeType == ExpressionType.New)
			{
				var expNew = exp as NewExpression;
				for (var a = 0; a < expNew.Arguments.Count; a++)
				{
					sb.Append(expContext.Utility.ParseExpression(expNew.Arguments[a]));
					if (isDesc) sb.Append(" desc");
					sb.Append(",");
				}
			}
			else
			{
				sb.Append(expContext.ParsedContent["column"]);
				if (isDesc) sb.Append(" desc");
				sb.Append(",");
			}
			return that;
		}
		public static TValue ToValue<TValue>(this ISqlOver<TValue> that)
		{
			var sql = expSbLast.Sb.ToString().TrimEnd(',');
			if (expSbLast.IsOver) sql = $"{sql})";
			expSbLast.Sb.Clear();
			expSb.Value.RemoveAt(expSb.Value.Count - 1);
			expContext.Result = sql;
			return default;
		}
		public interface ISqlOver<TValue> { }
		#endregion

		#region case when .. then .. when .. then .. end
		public static ICaseWhenEnd Case()
		{
			if (expSb.Value == null) expSb.Value = new List<ExpSbInfo>();
			expSb.Value.Add(new ExpSbInfo());
			expSbLast.Sb.Append("case ");
			return null;
		}
		public static ICaseWhenEnd<TValue> When<TValue>(this ICaseWhenEnd that, bool test, TValue then)
		{
			expSbLast.Sb.Append($"\r\n{"".PadRight(expSb.Value.Count * 2)}when ").Append(expContext.ParsedContent["test"]).Append(" then ").Append(expContext.ParsedContent["then"]);
			return null;
		}
		public static ICaseWhenEnd<TValue> When<TValue>(this ICaseWhenEnd<TValue> that, bool test, TValue then)
		{
			expSbLast.Sb.Append($"\r\n{"".PadRight(expSb.Value.Count * 2)}when ").Append(expContext.ParsedContent["test"]).Append(" then ").Append(expContext.ParsedContent["then"]);
			return null;
		}
		public static ICaseWhenEnd<TValue> Else<TValue>(this ICaseWhenEnd<TValue> that, TValue then)
		{
			expSbLast.Sb.Append($"\r\n{"".PadRight(expSb.Value.Count * 2)}else ").Append(expContext.ParsedContent["then"]);
			return null;
		}
		public static TValue End<TValue>(this ICaseWhenEnd<TValue> that)
		{
			var sql = expSbLast.Sb.Append($"\r\n{"".PadRight(expSb.Value.Count * 2 - 2)}end").ToString();
			expSbLast.Sb.Clear();
			expSb.Value.RemoveAt(expSb.Value.Count - 1);
			expContext.Result = sql;
			return default;
		}
		public interface ICaseWhenEnd { }
		public interface ICaseWhenEnd<TValue> { }
		#endregion

		#region group_concat
		public static IGroupConcat GroupConcat(object column)
		{
			if (expSb.Value == null) expSb.Value = new List<ExpSbInfo>();
			expSb.Value.Add(new ExpSbInfo());
			expSbLast.Sb.Append("group_concat(").Append(expContext.ParsedContent["column"]);
			return null;
		}
		public static IGroupConcat Distinct(this IGroupConcat that)
		{
			if (expSbLast.IsDistinct == false)
			{
				expSbLast.Sb.Insert(expSbLast.Sb.ToString().LastIndexOf("group_concat(") + 13, "distinct ");
				expSbLast.IsDistinct = true;
			}
			return that;
		}
		public static IGroupConcat Separator(this IGroupConcat that, object separator)
		{
			if (expSbLast.IsOrderBy) expSbLast.Sb.Remove(expSbLast.Sb.Length - 1, 1);
			expSbLast.Sb.Append(" separator ").Append(expContext.ParsedContent["separator"]);
			return that;
		}
		public static IGroupConcat OrderBy(this IGroupConcat that, object column) => OrderByPriv(that, false);
		public static IGroupConcat OrderByDescending(this IGroupConcat that, object column) => OrderByPriv(that, true);
		static IGroupConcat OrderByPriv(this IGroupConcat that, bool isDesc)
		{
			var sb = expSbLast.Sb;
			if (expSbLast.IsOrderBy == false)
			{
				sb.Append(" order by ");
				expSbLast.IsOrderBy = true;
			}
			var exp = expContext.RawExpression["column"];
			if (exp.NodeType == ExpressionType.New)
			{
				var expNew = exp as NewExpression;
				for (var a = 0; a < expNew.Arguments.Count; a++)
				{
					sb.Append(expContext.Utility.ParseExpression(expNew.Arguments[a]));
					if (isDesc) sb.Append(" desc");
					sb.Append(",");
				}
			}
			else
			{
				sb.Append(expContext.ParsedContent["column"]);
				if (isDesc) sb.Append(" desc");
				sb.Append(",");
			}
			return that;
		}
		public static string ToValue(this IGroupConcat that)
		{
			var sql = expSbLast.Sb.ToString().TrimEnd(',');
			expSbLast.Sb.Clear();
			expSb.Value.RemoveAt(expSb.Value.Count - 1);
			expContext.Result = $"{sql})";
			return default;
		}
		public interface IGroupConcat { }
		#endregion

		#region string.Join 反射处理，此块代码用于反射，所以别修改定义
		public static string StringJoinSqliteGroupConcat(object column, object delimiter)
		{
			expContext.Result = $"group_concat({expContext.ParsedContent["column"]},{expContext.ParsedContent["delimiter"]})";
			return null;
		}
		public static string StringJoinPgsqlGroupConcat(object column, object delimiter)
		{
			expContext.Result = $"string_agg(({expContext.ParsedContent["column"]})::text,{expContext.ParsedContent["delimiter"]})";
			return null;
		}
		public static string StringJoinMySqlGroupConcat(object column, object delimiter)
		{
			expContext.Result = $"group_concat({expContext.ParsedContent["column"]} separator {expContext.ParsedContent["delimiter"]})";
			return null;
		}
		public static string StringJoinOracleGroupConcat(object column, object delimiter)
		{
			string orderby = null;
			var subSelect = expContext._tsc?.subSelect001;
			if (subSelect != null)
			{
				orderby = subSelect?._orderby?.Trim('\r', '\n');
				if (string.IsNullOrEmpty(orderby))
				{
					var subSelectTb1 = subSelect._tables.FirstOrDefault();
					if (subSelectTb1 != null && subSelectTb1.Table.Primarys.Any() == true)
						orderby = $"order by {string.Join(",", subSelectTb1.Table.Primarys.Select(a => $"{subSelectTb1.Alias}.{subSelect._commonUtils.QuoteSqlName(a.Attribute.Name)}"))}";
				}
			}
			if (string.IsNullOrEmpty(orderby)) orderby = "order by 1";
			expContext.Result = $"listagg(to_char({expContext.ParsedContent["column"]}),{expContext.ParsedContent["delimiter"]}) within group({orderby})";
			return null;
		}
		public static string StringJoinFirebirdList(object column, object delimiter)
		{
			expContext.Result = $"list({expContext.ParsedContent["column"]},{expContext.ParsedContent["delimiter"]})";
			return null;
		}
		public static string StringJoinGBaseWmConcatText(object column, object delimiter)
		{
			if (expContext.ParsedContent["delimiter"] == "','")
				expContext.Result = $"wm_concat_text({expContext.ParsedContent["column"]})";
			else
				throw new NotImplementedException(CoreErrorStrings.GBase_NotSupport_OtherThanCommas);
			//expContext.Result = $"replace(wm_concat_text({expContext.ParsedContent["column"]}), ',', {expContext.ParsedContent["delimiter"]})";
			return null;
		}
		#endregion
	}
}
