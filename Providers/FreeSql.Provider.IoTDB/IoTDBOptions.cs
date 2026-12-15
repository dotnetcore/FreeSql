using System;
using System.Data.Common;
using Apache.IoTDB.Data;

namespace FreeSql.IoTDB
{
    internal sealed class IoTDBOptions
    {
        public string ConnectionString { get; private set; }
        public string Database { get; private set; }
        public bool UseTableModel { get; private set; }
        public bool UseAdoConnectionPool { get; private set; }

        public static IoTDBOptions Parse(string connectionString, bool? defaultTableModel = null)
        {
            var options = new IoTDBOptions();
            options.UseTableModel = defaultTableModel ?? false;
            if (connectionString == null) return options;

            var raw = connectionString;
            if (raw.StartsWith("AdoConnectionPool,", StringComparison.OrdinalIgnoreCase))
            {
                options.UseAdoConnectionPool = true;
                raw = raw.Substring("AdoConnectionPool,".Length);
            }

            var builder = new DbConnectionStringBuilder { ConnectionString = raw };
            foreach (var key in new[] { "Database", "DefaultDatabase", "Initial Catalog", "db" })
            {
                if (!builder.TryGetValue(key, out var value)) continue;
                if (options.Database == null) options.Database = Convert.ToString(value);
                builder.Remove(key);
            }

            foreach (var key in new[] { "Model", "SqlDialect", "sql_dialect" })
            {
                if (!builder.TryGetValue(key, out var value)) continue;
                var model = Convert.ToString(value)?.Trim();
                if (string.Equals(model, "Tree", StringComparison.OrdinalIgnoreCase)) options.UseTableModel = false;
                else if (string.Equals(model, "Table", StringComparison.OrdinalIgnoreCase)) options.UseTableModel = true;
                else throw new ArgumentException($"IoTDB model '{model}' is not supported. Use Tree or Table.", key);
                builder.Remove(key);
            }

            var driverBuilder = new IoTDBConnectionStringBuilder(builder.ConnectionString);
            options.ConnectionString = driverBuilder.ConnectionString;
            return options;
        }
    }
}
