# FreeSql IoTDB Provider

FreeSql provider for Apache IoTDB 2.x using the Tree model and the official `Apache.IoTDB.Data` client.

```csharp
var fsql = new FreeSqlBuilder()
    .UseConnectionString(
        DataType.IoTDB,
        "DataSource=127.0.0.1;Port=6667;Username=root;Password=root")
    .UseAutoSyncStructure(false)
    .Build();
```

Map each entity to one absolute IoTDB device path. The `time` member is the timestamp column and must use `DateTime` or `long`; all other members are measurements.

```csharp
[Table(Name = "root.factory.pump01")]
public class PumpReading
{
    [Column(IsPrimary = true)]
    public DateTime time { get; set; }

    public double pressure { get; set; }
    public bool running { get; set; }
}
```

Supported measurements map to IoTDB `BOOLEAN`, `INT32`, `INT64`, `FLOAT`, `DOUBLE`, `TEXT`, `BLOB`, `DATE`, and `TIMESTAMP`. `CodeFirst.SyncStructure` creates missing measurement timeseries with idempotent DDL. Inserts must include `time`; `ExecuteAffrows` splits a batch into one IoTDB `INSERT` statement per record. Normal single-device selection, filters, ordering, `LIMIT`/`OFFSET`, and parameterized ADO commands are supported.

IoTDB Tree is not a relational database. This provider rejects joins, generic `GROUP BY`/`HAVING`, `UPDATE`, atomic upsert, identity/returning operations, partition routing, and deletes without a time predicate. Use raw IoTDB SQL for Tree-specific queries such as `GROUP BY TIME`. Transactions and multi-device entity queries are not exposed as supported features.

When constructing connection strings, use the driver's `DataSource`, `Port`, `Username`, and `Password` keywords. A `Database` option accepted by FreeSql is retained for DbFirst filtering; entities still map to full IoTDB device paths.

## Table model

Select the table model with `Model=Table` and provide a database in the connection string. The entity table name is a table identifier, optionally qualified by a database name.

The entity must contain one `time` property mapped to `DateTime` or `long`. The server supplies the time column when CodeFirst creates a table, so CodeFirst leaves that column out of the DDL. By default, primary entity columns become TAG columns and the remaining columns become FIELD columns. Use the provider's column-role attribute when a column needs to be an ATTRIBUTE or when a non-primary column should be a TAG. TAG and ATTRIBUTE columns must use the string type.

CodeFirst creates missing tables, DbFirst reads tables and their column categories, and normal single-table queries and inserts use the table model. Joins, transactions, updates, atomic upserts, returning operations, and partition routing are not supported. Deletes require a time predicate.
