using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq;
using FreeSql.Internal;
using FreeSql.Internal.CommonProvider;
using FreeSql.Internal.Model;
using FreeSql.Internal.ObjectPool;
using Apache.IoTDB.Data;

namespace FreeSql.IoTDB
{
    internal class IoTDBAdo : AdoProvider
    {
        public string Database { get; }
        public bool UseTableModel { get; }

        public IoTDBAdo() : base(DataType.IoTDB, null, null) { }

        public IoTDBAdo(CommonUtils util, string masterConnectionString, string[] slaveConnectionStrings,
            Func<DbConnection> connectionFactory) : base(DataType.IoTDB, masterConnectionString, slaveConnectionStrings)
        {
            _util = util;
            var master = IoTDBOptions.Parse(masterConnectionString);
            Database = master.Database;
            UseTableModel = master.UseTableModel;
            ConnectionString = master.ConnectionString;

            if (connectionFactory != null)
            {
                if (UseTableModel)
                    throw new NotSupportedException("The custom IoTDB connection factory cannot configure the Table SQL dialect. Use the provider-managed connection pool for Table model connections.");
                var pool = new DbConnectionPool(DataType.IoTDB, connectionFactory);
                ConnectionString = pool.TestConnection?.ConnectionString;
                MasterPool = pool;
                return;
            }

            if (!string.IsNullOrEmpty(master.ConnectionString))
            {
                MasterPool = new DbConnectionStringPool(DataType.IoTDB, CoreErrorStrings.S_MasterDatabase,
                    () => CreateConnection(master));
            }

            foreach (var connectionString in slaveConnectionStrings ?? Array.Empty<string>())
            {
                var slave = IoTDBOptions.Parse(connectionString, UseTableModel);
                if (slave.UseTableModel != UseTableModel)
                    throw new ArgumentException("All IoTDB connections in a FreeSql provider must use the same model.", nameof(slaveConnectionStrings));
                SlavePools.Add(new DbConnectionStringPool(DataType.IoTDB,
                    $"{CoreErrorStrings.S_SlaveDatabase}{SlavePools.Count + 1}",
                    () => CreateConnection(slave)));
            }
        }

        static DbConnection CreateConnection(IoTDBOptions options)
        {
            if (options.UseTableModel) return new IoTDBTableConnection(options.ConnectionString, options.Database);
            return new Apache.IoTDB.Data.IoTDBConnection(options.ConnectionString);
        }

        public override object AddslashesProcessParam(object param, Type mapType, ColumnInfo mapColumn)
        {
            if (mapType != null && param != null && mapType != param.GetType() && !(param is System.Collections.IEnumerable))
                param = Utils.GetDataReaderValue(mapType, param);
            return IoTDBSqlParameterBinder.ToLiteral(param);
        }

        public override DbCommand CreateCommand() => UseTableModel ? (DbCommand)new IoTDBTableCommand() : new IoTDBCommand();

        public override DbParameter[] GetDbParamtersByObject(string sql, object obj)
        {
            return Utils.GetDbParamtersByObject<DbParameter>(sql, obj, "@", (name, type, value) =>
            {
                var parameter = new IoTDBParameter("@" + name, value);
                var dbType = _util._orm.CodeFirst.GetDbInfo(type)?.type;
                if (dbType != null) parameter.DbType = (DbType)dbType.Value;
                return parameter;
            });
        }

        public override void ReturnConnection(IObjectPool<DbConnection> pool, Object<DbConnection> conn, Exception ex)
        {
            if (ex == null) pool.Return(conn);
            else pool.Return(conn, true);
        }
    }
}
