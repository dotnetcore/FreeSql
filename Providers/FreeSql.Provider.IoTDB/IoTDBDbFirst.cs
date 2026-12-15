using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using FreeSql.DatabaseModel;
using FreeSql.Internal;

namespace FreeSql.IoTDB
{
    internal sealed class IoTDBDbFirst : IDbFirst
    {
        readonly IFreeSql _orm;
        readonly CommonUtils _commonUtils;

        public IoTDBDbFirst(IFreeSql orm, CommonUtils commonUtils)
        {
            _orm = orm;
            _commonUtils = commonUtils;
        }

        public List<string> GetDatabases() => _orm.Ado.Query<string>(CommandType.Text, "SHOW DATABASES").Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        public List<DbTableInfo> GetTablesByDatabase(params string[] database)
        {
            if ((_orm.Ado as IoTDBAdo)?.UseTableModel == true)
                return GetTableModelTables(database);

            var prefix = database?.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
            if (string.IsNullOrWhiteSpace(prefix)) prefix = (_orm.Ado as IoTDBAdo)?.Database;
            var sql = string.IsNullOrWhiteSpace(prefix)
                ? "SHOW TIMESERIES root.**"
                : "SHOW TIMESERIES " + IoTDBUtils.RequireDevicePath(prefix) + ".**";
            var rows = _orm.Ado.ExecuteArray(CommandType.Text, sql);
            var tableColumns = new Dictionary<string, List<DbColumnInfo>>(StringComparer.OrdinalIgnoreCase);

            foreach (var row in rows)
            {
                if (row == null || row.Length == 0) continue;
                var path = Convert.ToString(row[0]);
                if (string.IsNullOrWhiteSpace(path)) continue;
                var split = path.Split('.');
                if (split.Length < 4) continue;
                var device = string.Join(".", split.Take(split.Length - 1));
                var typeName = row.Length > 3 ? Convert.ToString(row[3]) : "TEXT";
                var type = ParseDataType(typeName);
                if (!tableColumns.TryGetValue(device, out var columns)) tableColumns.Add(device, columns = new List<DbColumnInfo>());
                columns.Add(new DbColumnInfo
                {
                    Name = split[split.Length - 1],
                    CsType = type.CsType,
                    DbType = (int)type.DbType,
                    DbTypeText = type.DbName,
                    DbTypeTextFull = type.DbName,
                    IsNullable = true,
                    Position = columns.Count + 1
                });
            }

            return tableColumns.Select(pair =>
            {
                var dbTable = new DbTableInfo { Id = pair.Key, Name = pair.Key, Schema = ExtractDatabaseName(pair.Key), Type = DbTableType.TABLE };
                var timeColumn = new DbColumnInfo
                {
                    Table = dbTable,
                    Name = "time",
                    CsType = typeof(DateTime),
                    DbType = (int)DbType.DateTime,
                    DbTypeText = "TIMESTAMP",
                    DbTypeTextFull = "TIMESTAMP",
                    IsPrimary = true,
                    IsNullable = false,
                    Position = 0
                };
                dbTable.Columns.Add(timeColumn);
                dbTable.Primarys.Add(timeColumn);
                foreach (var column in pair.Value)
                {
                    column.Table = dbTable;
                    dbTable.Columns.Add(column);
                }
                return dbTable;
            }).OrderBy(table => table.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        public DbTableInfo GetTableByName(string name, bool ignoreCase = true)
        {
            var comparer = ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            var parts = name?.Split('.');
            var tables = (_orm.Ado as IoTDBAdo)?.UseTableModel == true && parts?.Length == 2
                ? GetTablesByDatabase(parts[0])
                : GetTablesByDatabase();
            return tables.FirstOrDefault(table =>
                string.Equals(table.Name, name, comparer) ||
                string.Equals(string.IsNullOrWhiteSpace(table.Schema) ? table.Name : table.Schema + "." + table.Name, name, comparer));
        }

        public bool ExistsTable(string name, bool ignoreCase = true) => GetTableByName(name, ignoreCase) != null;

        public int GetDbType(DbColumnInfo column) => (int)ParseDataType(column.DbTypeText).DbType;
        public string GetCsConvert(DbColumnInfo column) => "(" + GetCsType(column) + ")";
        public string GetCsTypeValue(DbColumnInfo column) => GetCsType(column) + "." + (column.IsNullable ? "MinValue" : "MinValue");
        public string GetCsType(DbColumnInfo column) => ParseDataType(column.DbTypeText).CsType.FullName;
        public Type GetCsTypeInfo(DbColumnInfo column) => ParseDataType(column.DbTypeText).CsType;
        public string GetDataReaderMethod(DbColumnInfo column)
        {
            var type = GetCsTypeInfo(column);
            if (type == typeof(bool)) return "GetBoolean";
            if (type == typeof(int)) return "GetInt32";
            if (type == typeof(long)) return "GetInt64";
            if (type == typeof(float)) return "GetFloat";
            if (type == typeof(double)) return "GetDouble";
            if (type == typeof(DateTime)) return "GetDateTime";
            if (type == typeof(byte[])) return "GetFieldValue<byte[]>";
            return "GetString";
        }
        public string GetCsStringify(DbColumnInfo column) => "Convert.ToString({0}, System.Globalization.CultureInfo.InvariantCulture)";
        public string GetCsParse(DbColumnInfo column) => "Convert.ChangeType({0}, typeof(" + GetCsType(column) + "), System.Globalization.CultureInfo.InvariantCulture)";
        public List<DbEnumInfo> GetEnumsByDatabase(params string[] database) => new List<DbEnumInfo>();

        List<DbTableInfo> GetTableModelTables(string[] database)
        {
            var selectedDatabase = database?.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
            if (string.IsNullOrWhiteSpace(selectedDatabase)) selectedDatabase = (_orm.Ado as IoTDBAdo)?.Database;

            if (!string.IsNullOrWhiteSpace(selectedDatabase))
                return GetTableModelTablesInDatabase(selectedDatabase);

            return GetDatabases()
                .SelectMany(GetTableModelTablesInDatabase)
                .OrderBy(table => table.Schema, StringComparer.OrdinalIgnoreCase)
                .ThenBy(table => table.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        List<DbTableInfo> GetTableModelTablesInDatabase(string database)
        {
            var quotedDatabase = IoTDBUtils.QuoteDatabaseName(database);
            var tableRows = _orm.Ado.ExecuteArray(CommandType.Text, "SHOW TABLES FROM " + quotedDatabase);
            var tables = new List<DbTableInfo>();

            foreach (var row in tableRows)
            {
                if (row == null || row.Length == 0) continue;
                var tableName = Convert.ToString(row[0], System.Globalization.CultureInfo.InvariantCulture);
                if (string.IsNullOrWhiteSpace(tableName)) continue;

                var qualifiedName = database.Trim() + "." + tableName;
                var describeSql = "DESCRIBE " + IoTDBUtils.QuoteTableName(qualifiedName);
                var columns = _orm.Ado.ExecuteArray(CommandType.Text, describeSql);
                tables.Add(BuildTableModelTable(database.Trim(), tableName, columns));
            }

            return tables;
        }

        internal static DbTableInfo BuildTableModelTable(string database, string tableName, object[][] rows)
        {
            var table = new DbTableInfo
            {
                Id = string.IsNullOrWhiteSpace(database) ? tableName : database + "." + tableName,
                Schema = database,
                Name = tableName,
                Type = DbTableType.TABLE
            };
            var hasTimeColumn = false;

            foreach (var row in rows ?? Array.Empty<object[]>())
            {
                if (row == null || row.Length < 2) continue;
                var columnName = Convert.ToString(row[0], System.Globalization.CultureInfo.InvariantCulture);
                var dataType = Convert.ToString(row[1], System.Globalization.CultureInfo.InvariantCulture);
                var category = row.Length > 2
                    ? Convert.ToString(row[2], System.Globalization.CultureInfo.InvariantCulture)
                    : string.Empty;
                if (string.IsNullOrWhiteSpace(columnName) || string.IsNullOrWhiteSpace(dataType)) continue;

                var type = ParseDataType(dataType, true);
                var isTime = string.Equals(category, "TIME", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(columnName, "time", StringComparison.OrdinalIgnoreCase);
                var isTag = string.Equals(category, "TAG", StringComparison.OrdinalIgnoreCase);
                if (!isTime && !isTag &&
                    !string.Equals(category, "ATTRIBUTE", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(category, "FIELD", StringComparison.OrdinalIgnoreCase))
                    throw new NotSupportedException($"Table column '{columnName}' has an unsupported category '{category}'.");
                if (isTime && type.DbName != "TIMESTAMP")
                    throw new NotSupportedException($"Table TIME column '{columnName}' must use the TIMESTAMP type.");
                if ((isTag || string.Equals(category, "ATTRIBUTE", StringComparison.OrdinalIgnoreCase)) && type.DbName != "STRING")
                    throw new NotSupportedException($"Table TAG and ATTRIBUTE columns must use the STRING type. Invalid column: '{columnName}'.");

                var column = new DbColumnInfo
                {
                    Name = columnName,
                    CsType = isTime ? typeof(DateTime) : type.CsType,
                    DbType = (int)(isTime ? DbType.DateTime : type.DbType),
                    DbTypeText = isTime ? "TIMESTAMP" : type.DbName,
                    DbTypeTextFull = isTime ? "TIMESTAMP" : type.DbName,
                    IsPrimary = isTime || isTag,
                    IsNullable = !isTime && !isTag,
                    Position = table.Columns.Count
                };
                column.Table = table;
                table.Columns.Add(column);
                if (column.IsPrimary) table.Primarys.Add(column);
                if (isTime) hasTimeColumn = true;
            }

            if (!hasTimeColumn)
            {
                var timeColumn = new DbColumnInfo
                {
                    Table = table,
                    Name = "time",
                    CsType = typeof(DateTime),
                    DbType = (int)DbType.DateTime,
                    DbTypeText = "TIMESTAMP",
                    DbTypeTextFull = "TIMESTAMP",
                    IsPrimary = true,
                    IsNullable = false,
                    Position = 0
                };
                table.Columns.Insert(0, timeColumn);
                table.Primarys.Insert(0, timeColumn);
                for (var index = 1; index < table.Columns.Count; index++) table.Columns[index].Position = index;
            }

            return table;
        }

        static (Type CsType, DbType DbType, string DbName) ParseDataType(string value, bool strict = false)
        {
            switch ((value ?? string.Empty).Trim().ToUpperInvariant())
            {
                case "BOOLEAN": return (typeof(bool), DbType.Boolean, "BOOLEAN");
                case "INT32": return (typeof(int), DbType.Int32, "INT32");
                case "INT64": return (typeof(long), DbType.Int64, "INT64");
                case "FLOAT": return (typeof(float), DbType.Single, "FLOAT");
                case "DOUBLE": return (typeof(double), DbType.Double, "DOUBLE");
                case "BLOB": return (typeof(byte[]), DbType.Binary, "BLOB");
                case "TIMESTAMP": return (typeof(DateTime), DbType.DateTime, "TIMESTAMP");
                case "DATE": return (typeof(DateTime), DbType.Date, "DATE");
                case "STRING": return (typeof(string), DbType.String, "STRING");
                case "TEXT":
                    return (typeof(string), DbType.String, "TEXT");
                default:
                    if (strict) throw new NotSupportedException($"Table column type '{value}' is not supported.");
                    return (typeof(string), DbType.String, "TEXT");
            }
        }

        static string ExtractDatabaseName(string devicePath)
        {
            var parts = devicePath.Split('.');
            return parts.Length >= 3 ? string.Join(".", parts.Take(parts.Length - 1)) : null;
        }
    }
}
