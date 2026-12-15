using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using FreeSql.Internal;
using FreeSql.Internal.Model;
using Apache.IoTDB.Data;

namespace FreeSql.IoTDB
{
    internal sealed class IoTDBUtils : CommonUtils
    {
        static readonly Regex PathPattern = new Regex(@"^root(?:\.[\p{L}_$][\p{L}\p{N}_$-]*)+$", RegexOptions.Compiled);
        static readonly Regex TableNodePattern = new Regex(@"^[\p{L}_$][\p{L}\p{N}_$-]*$", RegexOptions.Compiled);

        public IoTDBUtils(IFreeSql orm) : base(orm) { }

        public override string Now => "now()";
        public override string NowUtc => "now()";

        public override DbParameter AppendParamter(List<DbParameter> parameters, string parameterName, ColumnInfo column, Type type, object value)
        {
            if (string.IsNullOrEmpty(parameterName)) parameterName = $"p_{parameters?.Count ?? 0}";
            var parameter = new IoTDBParameter(QuoteParamterName(parameterName), value);
            var dbType = _orm.CodeFirst.GetDbInfo(type)?.type;
            if (dbType != null) parameter.DbType = (DbType)dbType.Value;
            parameters?.Add(parameter);
            return parameter;
        }

        public override DbParameter[] GetDbParamtersByObject(string sql, object obj) =>
            Utils.GetDbParamtersByObject<DbParameter>(sql, obj, "@", (name, type, value) =>
            {
                var parameter = new IoTDBParameter("@" + name, value);
                var dbType = _orm.CodeFirst.GetDbInfo(type)?.type;
                if (dbType != null) parameter.DbType = (DbType)dbType.Value;
                return parameter;
            });

        public override string FormatSql(string sql, params object[] args)
        {
            if (sql == null) return null;
            var literals = (args ?? Array.Empty<object>()).Select(value => (object)IoTDBSqlParameterBinder.ToLiteral(value)).ToArray();
            return string.Format(CultureInfo.InvariantCulture, sql, literals);
        }

        public override string QuoteSqlNameAdapter(params string[] name)
        {
            if (name == null || name.Length == 0) return string.Empty;
            if (name.Length == 1)
            {
                var value = (name[0] ?? string.Empty).Trim();
                if (value.StartsWith("(", StringComparison.Ordinal) && value.EndsWith(")", StringComparison.Ordinal)) return value;
                if ((_orm.Ado as IoTDBAdo)?.UseTableModel == true)
                {
                    if (value.StartsWith("`", StringComparison.Ordinal) && value.EndsWith("`", StringComparison.Ordinal)) return value;
                    return IsTableName(value) ? QuoteTableName(value) : QuoteIdentifier(value);
                }
                if (IsDevicePath(value)) return value;
                if (value.StartsWith("`", StringComparison.Ordinal) && value.EndsWith("`", StringComparison.Ordinal)) return value;
                return "`" + value.Replace("`", "``") + "`";
            }
            if ((_orm.Ado as IoTDBAdo)?.UseTableModel == true) return string.Join(".", name.Select(QuoteIdentifier));
            return string.Join(".", name.Select(part => QuotePathNode(part)));
        }

        public override string TrimQuoteSqlName(string name)
        {
            var value = (name ?? string.Empty).Trim();
            if (value.StartsWith("(", StringComparison.Ordinal) && value.EndsWith(")", StringComparison.Ordinal)) return value;
            return value.Replace("`.`", ".").Trim('`');
        }

        public override string[] SplitTableName(string name) => new[] { name };
        public override string QuoteParamterName(string name) => "@" + name;
        public override string QuoteWriteParamterAdapter(Type type, string paramterName) => paramterName;
        protected override string QuoteReadColumnAdapter(Type type, Type mapType, string columnName) => columnName;
        public override string IsNull(string sql, object value) => $"coalesce({sql}, {IoTDBSqlParameterBinder.ToLiteral(value)})";
        public override string StringConcat(string[] objs, Type[] types) => string.Join(" || ", objs);
        public override string Mod(string left, string right, Type leftType, Type rightType) => $"({left} % {right})";
        public override string Div(string left, string right, Type leftType, Type rightType) => $"({left} / {right})";

        public override string GetNoneParamaterSqlValue(List<DbParameter> specialParams, string specialParamFlag, ColumnInfo col, Type type, object value) =>
            IoTDBSqlParameterBinder.ToLiteral(value);

        internal static bool IsDevicePath(string value) => !string.IsNullOrWhiteSpace(value) && PathPattern.IsMatch(value);

        internal static string RequireDevicePath(string value)
        {
            if (!IsDevicePath(value))
                throw new ArgumentException($"IoTDB Tree entity names must be absolute device paths such as root.database.device. Invalid path: '{value}'.");
            return value;
        }

        internal static string RequireTableName(string value)
        {
            if (!IsTableName(value))
                throw new ArgumentException($"IoTDB Table entity names must be a table identifier or a database-qualified table identifier. Invalid name: '{value}'.");
            return value.Trim();
        }

        internal static string QuoteTableName(string value) => string.Join(".", RequireTableName(value).Split('.').Select(QuoteIdentifier));

        internal static string QuoteDatabaseName(string value)
        {
            var database = (value ?? string.Empty).Trim();
            if (!TableNodePattern.IsMatch(database))
                throw new ArgumentException($"Invalid Table database identifier '{value}'.");
            return QuoteIdentifier(database);
        }

        internal static string QuoteTableColumnName(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Contains("."))
                throw new ArgumentException($"Invalid IoTDB Table column name '{value}'.");
            return QuoteIdentifier(value);
        }

        static bool IsTableName(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            var nodes = value.Trim().Split('.');
            return nodes.Length <= 2 && nodes.All(node => TableNodePattern.IsMatch(node));
        }

        static string QuoteIdentifier(string value)
        {
            var node = (value ?? string.Empty).Trim();
            if (!TableNodePattern.IsMatch(node)) throw new ArgumentException($"Invalid IoTDB Table identifier '{value}'.");
            return "`" + node.Replace("`", "``") + "`";
        }

        static string QuotePathNode(string value)
        {
            var node = (value ?? string.Empty).Trim();
            if (node.Length == 0 || node.IndexOfAny(new[] { '.', ';', '\'', '"', '\r', '\n' }) >= 0)
                throw new ArgumentException($"Invalid IoTDB path node '{value}'.");
            return "`" + node.Replace("`", "``") + "`";
        }
    }
}
