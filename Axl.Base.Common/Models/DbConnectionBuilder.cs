using System;
using System.Text;
using Axl.Base.Statics;

namespace Axl.Base.Models
{
    /// <summary>
    /// Fluent builder for constructing database connection strings with support for
    /// multiple RDBMS engines (SQL Server, MySQL, PostgreSQL, SQLite) and encrypted strings.
    /// </summary>
    public class DbConnectionBuilder
    {
        private DatabaseEngineType _engine = DatabaseEngineType.SqlServer;
        private string _server = "localhost";
        private int _port = 0;
        private string _database = string.Empty;
        private string _userId = string.Empty;
        private string _password = string.Empty;
        private bool _integratedSecurity = false;
        private int _timeoutSec = 30;
        private bool _trustServerCertificate = true;
        private bool _encrypt = false;
        private string _sqliteFilePath = string.Empty;
        private string _customRawConnectionString = string.Empty;

        public static DbConnectionBuilder Create(DatabaseEngineType engine = DatabaseEngineType.SqlServer)
        {
            return new DbConnectionBuilder().ForEngine(engine);
        }

        public DbConnectionBuilder ForEngine(DatabaseEngineType engine)
        {
            _engine = engine;
            if (_port == 0)
            {
                switch (engine)
                {
                    case DatabaseEngineType.SqlServer: _port = 1433; break;
                    case DatabaseEngineType.MySql: _port = 3306; break;
                    case DatabaseEngineType.PostgreSql: _port = 5432; break;
                }
            }
            return this;
        }

        public DbConnectionBuilder WithServer(string server, int port = 0)
        {
            if (!string.IsNullOrEmpty(server)) _server = server.Trim();
            if (port > 0) _port = port;
            return this;
        }

        public DbConnectionBuilder WithDatabase(string database)
        {
            if (!string.IsNullOrEmpty(database)) _database = database.Trim();
            return this;
        }

        public DbConnectionBuilder WithCredentials(string userId, string password)
        {
            _userId = userId?.Trim() ?? string.Empty;
            _password = password ?? string.Empty;
            _integratedSecurity = false;
            return this;
        }

        public DbConnectionBuilder WithIntegratedSecurity(bool integrated = true)
        {
            _integratedSecurity = integrated;
            return this;
        }

        public DbConnectionBuilder WithTimeout(int timeoutSec)
        {
            if (timeoutSec > 0) _timeoutSec = timeoutSec;
            return this;
        }

        public DbConnectionBuilder WithSslOptions(bool trustServerCertificate = true, bool encrypt = false)
        {
            _trustServerCertificate = trustServerCertificate;
            _encrypt = encrypt;
            return this;
        }

        public DbConnectionBuilder WithSqliteFile(string filePath)
        {
            _engine = DatabaseEngineType.Sqlite;
            _sqliteFilePath = filePath?.Trim() ?? string.Empty;
            return this;
        }

        public DbConnectionBuilder FromRaw(string rawConnectionString)
        {
            _customRawConnectionString = rawConnectionString?.Trim() ?? string.Empty;
            return this;
        }

        public DatabaseEngineType Engine => _engine;

        public string Build()
        {
            if (!string.IsNullOrEmpty(_customRawConnectionString))
            {
                // Si la cadena ya viene encriptada, la desencripta
                return ResolveConnectionString(_customRawConnectionString);
            }

            switch (_engine)
            {
                case DatabaseEngineType.SqlServer:
                    return BuildSqlServerString();

                case DatabaseEngineType.MySql:
                    return BuildMySqlString();

                case DatabaseEngineType.PostgreSql:
                    return BuildPostgresString();

                case DatabaseEngineType.Sqlite:
                    return BuildSqliteString();

                default:
                    throw new NotSupportedException($"Database engine '{_engine}' is not supported.");
            }
        }

        private string BuildSqlServerString()
        {
            var sb = new StringBuilder();
            string hostTarget = _port > 0 && _port != 1433 ? $"{_server},{_port}" : _server;
            sb.Append($"Server={hostTarget};");

            if (!string.IsNullOrEmpty(_database))
                sb.Append($"Database={_database};");

            if (_integratedSecurity)
            {
                sb.Append("Integrated Security=SSPI;");
            }
            else
            {
                sb.Append($"User Id={_userId};Password={_password};");
            }

            sb.Append($"Connection Timeout={_timeoutSec};");
            if (_trustServerCertificate) sb.Append("TrustServerCertificate=True;");
            if (_encrypt) sb.Append("Encrypt=True;");
            else sb.Append("Encrypt=False;");

            return sb.ToString();
        }

        private string BuildMySqlString()
        {
            var sb = new StringBuilder();
            sb.Append($"Server={_server};");
            int port = _port > 0 ? _port : 3306;
            sb.Append($"Port={port};");

            if (!string.IsNullOrEmpty(_database))
                sb.Append($"Database={_database};");

            sb.Append($"Uid={_userId};Pwd={_password};");
            sb.Append($"Connection Timeout={_timeoutSec};");
            return sb.ToString();
        }

        private string BuildPostgresString()
        {
            var sb = new StringBuilder();
            sb.Append($"Host={_server};");
            int port = _port > 0 ? _port : 5432;
            sb.Append($"Port={port};");

            if (!string.IsNullOrEmpty(_database))
                sb.Append($"Database={_database};");

            sb.Append($"Username={_userId};Password={_password};");
            sb.Append($"Timeout={_timeoutSec};");
            return sb.ToString();
        }

        private string BuildSqliteString()
        {
            string path = string.IsNullOrEmpty(_sqliteFilePath) ? "settings.db" : _sqliteFilePath;
            return $"Data Source={path};Version=3;";
        }

        public static string ResolveConnectionString(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;

            // Intenta desencriptar por MachineInfo si es una cadena cifrada
            try
            {
                var decrypted = Encryption.Decrypt(input, MachineInfo.Hash(32));
                if (decrypted != "[Decryption Error]" && !string.IsNullOrEmpty(decrypted))
                {
                    return decrypted;
                }

                decrypted = Encryption.DecryptWithPool(input, MachineInfo.GetPossibleHashes(32));
                if (decrypted != "[Decryption Error]" && !string.IsNullOrEmpty(decrypted))
                {
                    return decrypted;
                }
            }
            catch { }

            return input;
        }
    }
}
