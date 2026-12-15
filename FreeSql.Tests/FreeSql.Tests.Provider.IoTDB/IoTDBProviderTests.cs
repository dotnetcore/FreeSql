using Apache.IoTDB.Data;
using FreeSql.DataAnnotations;
using FreeSql.IoTDB;
using System.Data;

namespace FreeSql.Tests.Provider.IoTDB;

public class IoTDBProviderTests
{
    [Fact]
    public void ParameterBinder_QuotesValuesAndIgnoresTokensInsideStringsAndComments()
    {
        var time = new DateTime(2026, 11, 18, 12, 0, 0, DateTimeKind.Utc);
        var parameters = new[]
        {
            new IoTDBParameter("@status", "ready' OR 1=1 --"),
            new IoTDBParameter("@time", time)
        };

        var sql = IoTDBSqlParameterBinder.Bind(
            "SELECT * FROM root.test.device WHERE status = @status AND time >= @time AND note = '@status' -- @missing",
            parameters);

        Assert.Contains("status = 'ready'' OR 1=1 --'", sql, StringComparison.Ordinal);
        Assert.Contains($"time >= {new DateTimeOffset(time).ToUnixTimeMilliseconds()}", sql, StringComparison.Ordinal);
        Assert.Contains("note = '@status' -- @missing", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void ParameterBinder_RejectsMissingAndUnusedParameters()
    {
        Assert.Throws<InvalidOperationException>(() => IoTDBSqlParameterBinder.Bind(
            "SELECT * FROM root.test.device WHERE value = @missing", Array.Empty<IoTDBParameter>()));

        Assert.Throws<InvalidOperationException>(() => IoTDBSqlParameterBinder.Bind(
            "SELECT * FROM root.test.device", new[] { new IoTDBParameter("@unused", 1) }));
    }

    [Fact]
    public void Select_UsesMappedTreePathAndLimit()
    {
        using var fsql = CreateFreeSql();

        var sql = fsql.Select<DeviceReading>()
            .Where(row => row.temperature >= 18)
            .OrderBy(row => row.time)
            .Limit(20)
            .ToSql();

        Assert.Contains("FROM root.test.device", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("temperature", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("LIMIT 20", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TreeProvider_RejectsUnsupportedMutationShapesAndUnboundedDelete()
    {
        using var fsql = CreateFreeSql();

        Assert.Throws<NotSupportedException>(() => fsql.Update<DeviceReading>().Set(row => row.temperature, 20).ToSql());
        Assert.Throws<NotSupportedException>(() => fsql.InsertOrUpdate<DeviceReading>().ToSql());
        Assert.Throws<InvalidOperationException>(() => fsql.Delete<DeviceReading>().ToSql());
    }

    [Fact]
    public void Insert_RequiresSingleStatementShapeAndDisablesBatchTransactions()
    {
        using var fsql = CreateFreeSql();
        var first = new DeviceReading { time = DateTime.UnixEpoch, temperature = 18, status = "ok" };
        var second = new DeviceReading { time = DateTime.UnixEpoch.AddSeconds(1), temperature = 19, status = "ok" };

        var sql = fsql.Insert(first).ToSql();
        Assert.Contains("INSERT INTO root.test.device", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("VALUES", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Throws<NotSupportedException>(() => fsql.Insert(new[] { first, second }).ToSql());
        Assert.Throws<NotSupportedException>(() => fsql.Insert<DeviceReading>().BatchOptions(10, 100, false));
        Assert.Throws<NotSupportedException>(() => fsql.Insert<DeviceReading>().BatchOptions(1, 100, true));
    }

    [Fact]
    public void CodeFirstMapsMeasurementTypesToIoTDBTypes()
    {
        using var fsql = CreateFreeSql();

        Assert.Equal("TIMESTAMP", fsql.CodeFirst.GetDbInfo(typeof(DateTime))?.dbtype);
        Assert.Equal("INT32", fsql.CodeFirst.GetDbInfo(typeof(int))?.dbtype);
        Assert.Equal("TEXT", fsql.CodeFirst.GetDbInfo(typeof(string))?.dbtype);
    }

    [Fact]
    public void TableModel_GeneratesTableDdlAndSqlWithoutChangingTreeDefaults()
    {
        using var fsql = CreateFreeSql("DataSource=127.0.0.1;Port=6667;Username=root;Password=root;Database=testdb;Model=Table");

        var ddl = fsql.CodeFirst.GetComparisonDDLStatements(typeof(TableDeviceReading));
        var select = fsql.Select<TableDeviceReading>()
            .Where(row => row.temperature >= 18)
            .OrderBy(row => row.time)
            .Limit(20)
            .ToSql();
        var insert = fsql.Insert(new TableDeviceReading
        {
            time = DateTime.UnixEpoch,
            deviceId = "sensor-1",
            location = "north",
            temperature = 18.5,
            status = "ready"
        }).ToSql();

        Assert.Contains("CREATE TABLE IF NOT EXISTS `device_readings`", ddl, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("`time`", ddl, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("`device_id` STRING TAG", ddl, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("`deviceType` STRING TAG", ddl, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("`location` STRING ATTRIBUTE", ddl, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("`temperature` DOUBLE FIELD", ddl, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("FROM `device_readings`", select, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("INSERT INTO `device_readings`", insert, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("`time`", insert, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Model=Table", fsql.Ado.ConnectionString, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TableModel_RejectsUnknownModelNames()
    {
        var exception = Assert.Throws<System.Reflection.TargetInvocationException>(() =>
            CreateFreeSql("DataSource=127.0.0.1;Port=6667;Model=Columnar"));
        Assert.IsType<ArgumentException>(exception.InnerException);
    }

    [Fact]
    public void TableModel_RequiresStringTagAndAttributeColumns()
    {
        using var fsql = CreateFreeSql("DataSource=127.0.0.1;Port=6667;Username=root;Password=root;Database=testdb;Model=Table");

        Assert.Throws<NotSupportedException>(() => fsql.CodeFirst.GetComparisonDDLStatements(typeof(InvalidTagColumn)));
        Assert.Throws<NotSupportedException>(() => fsql.CodeFirst.GetComparisonDDLStatements(typeof(InvalidAttributeColumn)));
    }

    [IoTDBRemoteFact]
    public void RemoteTableMetadata_ReadsTableAndColumnCategories()
    {
        var port = int.Parse(Environment.GetEnvironmentVariable("FREESQL_IOTDB_TEST_PORT")!);
        var user = Environment.GetEnvironmentVariable("FREESQL_IOTDB_TEST_USER") ?? "root";
        var password = Environment.GetEnvironmentVariable("FREESQL_IOTDB_TEST_PASSWORD") ?? "root";
        var database = "table_metadata_" + Guid.NewGuid().ToString("N");
        var connectionString = $"DataSource=127.0.0.1;Port={port};Username={user};Password={password};Model=Table";

        using (var admin = CreateFreeSql(connectionString))
            admin.Ado.ExecuteNonQuery("CREATE DATABASE `" + database + "`");

        try
        {
            using var fsql = CreateFreeSql(connectionString + ";Database=" + database);
            fsql.CodeFirst.SyncStructure(typeof(TableDeviceReading));

            var table = fsql.DbFirst.GetTableByName("device_readings");
            Assert.NotNull(table);
            Assert.Equal(database, table.Schema);
            Assert.Contains(table.Columns, column => column.Name == "device_id" && column.IsPrimary);
            Assert.Contains(table.Columns, column => column.Name == "location" && column.DbTypeText == "STRING");
            Assert.Contains(table.Columns, column => column.Name == "temperature" && column.DbTypeText == "DOUBLE");
        }
        finally
        {
            using var admin = CreateFreeSql(connectionString);
            admin.Ado.ExecuteNonQuery("DROP DATABASE `" + database + "`");
        }
    }

    [IoTDBRemoteFact]
    public void RemoteSmoke_RoundTripsParameterizedTreeRows()
    {
        var port = int.Parse(Environment.GetEnvironmentVariable("FREESQL_IOTDB_TEST_PORT")!);

        var user = Environment.GetEnvironmentVariable("FREESQL_IOTDB_TEST_USER") ?? "root";
        var password = Environment.GetEnvironmentVariable("FREESQL_IOTDB_TEST_PASSWORD") ?? "root";
        var database = "root.dbeco_freesql_" + Guid.NewGuid().ToString("N");
        var device = database + ".device";
        var connectionString = $"DataSource=127.0.0.1;Port={port};Username={user};Password={password}";
        var firstTime = DateTimeOffset.FromUnixTimeMilliseconds(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()).UtcDateTime;
        var secondTime = firstTime.AddSeconds(1);
        var created = false;

        using var fsql = new FreeSqlBuilder()
            .UseConnectionString(DataType.IoTDB, connectionString)
            .UseAutoSyncStructure(false)
            .Build();
        try
        {
            fsql.Ado.ExecuteNonQuery($"CREATE DATABASE {database}");
            created = true;
            fsql.CodeFirst.SyncStructure(typeof(DeviceReading), device, true);
            fsql.CodeFirst.SyncStructure(typeof(DeviceReading), device, true);
            var insert = $"INSERT INTO {device}(time,temperature,status) VALUES (@time,@temperature,@status)";
            fsql.Ado.ExecuteNonQuery(insert, new { time = firstTime, temperature = 18.75, status = "ready" });
            fsql.Ado.ExecuteNonQuery(insert, new { time = secondTime, temperature = 19.5, status = "ready" });

            var select = $"SELECT temperature, status FROM {device} WHERE temperature >= @minimum ORDER BY time ASC LIMIT 2";
            var rows = fsql.Ado.Query<DeviceReading>(select, new { minimum = 18.0 });
            Assert.Equal(2, rows.Count);
            Assert.Equal(firstTime, rows[0].time);
            Assert.Equal(18.75, rows[0].temperature, 6);
            Assert.Equal("ready", rows[0].status);
            Assert.Equal(secondTime, rows[1].time);
            Assert.Equal(19.5, rows[1].temperature, 6);
        }
        finally
        {
            if (created) fsql.Ado.ExecuteNonQuery($"DROP DATABASE {database}");
        }
    }

    private static IFreeSql CreateFreeSql(string connectionString = "DataSource=127.0.0.1;Port=6667;Username=root;Password=root") => new FreeSqlBuilder()
        .UseConnectionString(DataType.IoTDB, connectionString)
        .UseAutoSyncStructure(false)
        .Build();

    [Table(Name = "root.test.device")]
    private sealed class DeviceReading
    {
        [Column(IsPrimary = true)]
        public DateTime time { get; set; }

        public double temperature { get; set; }

        public string status { get; set; } = string.Empty;
    }

    [Table(Name = "device_readings")]
    private sealed class TableDeviceReading
    {
        [Column(IsPrimary = true)]
        public DateTime time { get; set; }

        [Column(Name = "device_id", IsPrimary = true)]
        public string deviceId { get; set; } = string.Empty;

        [IoTDBColumn(IoTDBColumnRole.Tag)]
        public string deviceType { get; set; } = string.Empty;

        [IoTDBColumn(IoTDBColumnRole.Attribute)]
        public string location { get; set; } = string.Empty;

        public double temperature { get; set; }

        public string status { get; set; } = string.Empty;
    }

    [Table(Name = "invalid_tag")]
    private sealed class InvalidTagColumn
    {
        [Column(IsPrimary = true)]
        public DateTime time { get; set; }

        [IoTDBColumn(IoTDBColumnRole.Tag)]
        public int deviceId { get; set; }

        public double temperature { get; set; }
    }

    [Table(Name = "invalid_attribute")]
    private sealed class InvalidAttributeColumn
    {
        [Column(IsPrimary = true)]
        public DateTime time { get; set; }

        [IoTDBColumn(IoTDBColumnRole.Attribute)]
        public bool enabled { get; set; }

        public double temperature { get; set; }
    }
}

public sealed class IoTDBRemoteFactAttribute : FactAttribute
{
    public IoTDBRemoteFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("FREESQL_IOTDB_TEST_PORT")))
            Skip = "Set FREESQL_IOTDB_TEST_PORT to a local IoTDB RPC tunnel to opt in.";
    }
}
