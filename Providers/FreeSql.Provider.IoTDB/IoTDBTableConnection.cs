using System;
using System.Data;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Apache.IoTDB;
using Apache.IoTDB.Data;

namespace FreeSql.IoTDB
{
    internal sealed class IoTDBTableConnection : DbConnection
    {
        private readonly string _database;
        private string _connectionString;
        private IoTDBConnectionStringBuilder _connectionOptions;
        private SessionPool _sessionPool;
        private ConnectionState _state;

        public IoTDBTableConnection(string connectionString, string database)
        {
            _database = database ?? string.Empty;
            SetConnectionString(connectionString);
        }

        internal SessionPool SessionPool => _sessionPool;
        internal int DefaultTimeout { get; set; } = 60;

        public override string ConnectionString
        {
            get => _connectionString;
            set
            {
                if (_state != ConnectionState.Closed)
                    throw new InvalidOperationException("The connection string cannot be changed while the connection is open.");
                SetConnectionString(value);
            }
        }

        public override string Database => _database;
        public override string DataSource => _connectionOptions.DataSource;
        public override string ServerVersion => throw new NotSupportedException();
        public override ConnectionState State => _state;

        public override void ChangeDatabase(string databaseName) =>
            throw new NotSupportedException("The Table model database is selected from the connection string.");

        public override void Open() => OpenAsync(CancellationToken.None).GetAwaiter().GetResult();

        public override async Task OpenAsync(CancellationToken cancellationToken)
        {
            if (_state == ConnectionState.Open) return;
            try
            {
                await _sessionPool.Open(_connectionOptions.Compression, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                ResetSessionPool();
                SetState(ConnectionState.Closed);
                throw;
            }
            SetState(ConnectionState.Open);
        }

        public override void Close()
        {
            if (_state == ConnectionState.Closed) return;
            try
            {
                _sessionPool.Close().GetAwaiter().GetResult();
            }
            catch
            {
                ResetSessionPool();
                throw;
            }
            finally
            {
                SetState(ConnectionState.Closed);
            }
        }

        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) =>
            throw new NotSupportedException("The IoTDB Table provider does not expose FreeSql transactions.");

        protected override DbCommand CreateDbCommand() => new IoTDBTableCommand { Connection = this };

        protected override void Dispose(bool disposing)
        {
            try
            {
                if (disposing) Close();
            }
            finally
            {
                if (disposing) _sessionPool?.Dispose();
                base.Dispose(disposing);
            }
        }

        private void SetConnectionString(string connectionString)
        {
            _connectionString = connectionString;
            _connectionOptions = new IoTDBConnectionStringBuilder(connectionString);
            _sessionPool?.Dispose();
            _sessionPool = CreateSessionPool();
        }

        private void ResetSessionPool()
        {
            var previousPool = _sessionPool;
            _sessionPool = CreateSessionPool();
            previousPool?.Dispose();
        }

        private SessionPool CreateSessionPool() =>
            new TableDialectSessionPoolBuilder().BuildTablePool(_connectionOptions, _database);

        private void SetState(ConnectionState state)
        {
            var previous = _state;
            if (previous == state) return;
            _state = state;
            OnStateChange(new StateChangeEventArgs(previous, state));
        }

        private sealed class TableDialectSessionPoolBuilder : SessionPool.Builder
        {
            public SessionPool BuildTablePool(IoTDBConnectionStringBuilder options, string database)
            {
                base.SetSqlDialect("table");
                if (!string.IsNullOrWhiteSpace(database)) base.SetDatabase(database);
                SetHost(options.DataSource);
                SetPort(options.Port);
                SetUsername(options.Username);
                SetPassword(options.Password);
                SetFetchSize(options.FetchSize);
                SetZoneId(options.ZoneId);
                SetPoolSize(options.PoolSize);
                SetEnableRpcCompression(options.Compression);
                SetConnectionTimeoutInMs(options.TimeOut);
                return base.Build();
            }
        }
    }
}
