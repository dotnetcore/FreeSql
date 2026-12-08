using System;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Apache.IoTDB.Data;
using Apache.IoTDB.DataStructure;

namespace FreeSql.IoTDB
{
    internal sealed class IoTDBTableCommand : DbCommand
    {
        private readonly IoTDBParameterCollection _parameters = new TableParameterCollection();
        private string _commandText;
        private int _commandTimeout = 60;
        private CommandType _commandType = CommandType.Text;
        private UpdateRowSource _updatedRowSource = UpdateRowSource.Both;
        private IoTDBTableConnection _connection;

        public override string CommandText { get => _commandText; set => _commandText = value; }
        public override int CommandTimeout { get => _commandTimeout; set => _commandTimeout = value; }
        public override CommandType CommandType { get => _commandType; set => _commandType = value; }
        public override bool DesignTimeVisible { get; set; }
        public override UpdateRowSource UpdatedRowSource { get => _updatedRowSource; set => _updatedRowSource = value; }
        protected override DbConnection DbConnection { get => _connection; set => _connection = value as IoTDBTableConnection; }
        protected override DbParameterCollection DbParameterCollection => _parameters;
        protected override DbTransaction DbTransaction
        {
            get => null;
            set
            {
                if (value != null) throw new NotSupportedException("The IoTDB Table provider does not expose FreeSql transactions.");
            }
        }

        public override void Cancel() { }
        public override void Prepare() { }
        protected override DbParameter CreateDbParameter() => new IoTDBParameter();

        public override int ExecuteNonQuery() => ExecuteNonQueryAsync(CancellationToken.None).GetAwaiter().GetResult();

        public override async Task<int> ExecuteNonQueryAsync(CancellationToken cancellationToken)
        {
            var connection = RequireConnection();
            if (connection.State != ConnectionState.Open) await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            foreach (var statement in IoTDBSqlParameterBinder.SplitStatements(BoundSql()))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var status = await connection.SessionPool.ExecuteNonQueryStatementAsync(statement).ConfigureAwait(false);
                if (status < 0) throw new DataException("IoTDB rejected the non-query statement.");
            }
            return 0;
        }

        public override object ExecuteScalar() => ExecuteScalarAsync(CancellationToken.None).GetAwaiter().GetResult();

        public override async Task<object> ExecuteScalarAsync(CancellationToken cancellationToken)
        {
            using (var reader = await ExecuteDbDataReaderAsync(CommandBehavior.SingleRow, cancellationToken).ConfigureAwait(false))
                return await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ? reader.GetValue(0) : null;
        }

        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) =>
            ExecuteDbDataReaderAsync(behavior, CancellationToken.None).GetAwaiter().GetResult();

        protected override async Task<DbDataReader> ExecuteDbDataReaderAsync(CommandBehavior behavior, CancellationToken cancellationToken)
        {
            var connection = RequireConnection();
            if (connection.State != ConnectionState.Open) await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            var data = await connection.SessionPool.ExecuteQueryStatementAsync(BoundSql(), (long)CommandTimeout * 1000).ConfigureAwait(false);
            Action closeConnection = null;
            if ((behavior & CommandBehavior.CloseConnection) != 0) closeConnection = connection.Close;
            return new IoTDBSessionDataReader(data, closeConnection);
        }

        private string BoundSql()
        {
            if (CommandType != CommandType.Text)
                throw new NotSupportedException("Only text commands are supported by the IoTDB Table provider.");
            return IoTDBSqlParameterBinder.Bind(CommandText, Parameters.Cast<DbParameter>());
        }

        private IoTDBTableConnection RequireConnection() => _connection ??
            throw new InvalidOperationException("An IoTDB Table connection is required to execute this command.");

        private sealed class TableParameterCollection : IoTDBParameterCollection { }
    }
}
