using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using Axl.Base.Interfaces;
using Axl.Base.Models;
using Axl.Base.Statics;

namespace Axl.Base.Epo.Data
{
    /// <summary>
    /// Lightweight SQL Server engine with in-memory connection string encryption,
    /// robust exception handling and standardized <see cref="Result{T}"/> responses.
    /// </summary>
    public class MsSqlEngine
    {
        private readonly string _connectionString;
        private readonly ILog _log;

        /// <summary>
        /// Initializes a new instance of <see cref="MsSqlEngine"/>, encrypting the connection string in RAM using hardware identifiers.
        /// </summary>
        /// <param name="connectionString">Plaintext connection string to SQL Server.</param>
        /// <param name="log">Optional logger instance implementing <see cref="ILog"/>.</param>
        public MsSqlEngine(string connectionString, ILog log = null)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new ArgumentNullException(nameof(connectionString), "Connection string cannot be null or empty.");
            }

            _connectionString = Encryption.Encrypt(connectionString, MachineInfo.Hash(32));
            _log = log;
        }

        /// <summary>
        /// Tests connectivity against the SQL Server instance with a fast timeout ping.
        /// </summary>
        /// <param name="timeoutSeconds">Connection and execution timeout in seconds.</param>
        /// <returns><see cref="Result{T}"/> containing true if connected successfully, or failure details.</returns>
        public Result<bool> TestConnection(int timeoutSeconds = 10)
        {
            try
            {
                var decryptedConn = DecryptConnectionString();
                var builder = new SqlConnectionStringBuilder(decryptedConn)
                {
                    ConnectTimeout = timeoutSeconds
                };

                using (var conn = new SqlConnection(builder.ConnectionString))
                {
                    conn.Open();
                    using (var cmd = new SqlCommand("SELECT 1", conn))
                    {
                        cmd.CommandTimeout = timeoutSeconds;
                        cmd.ExecuteScalar();
                    }
                }

                return Result<bool>.Success(true);
            }
            catch (SqlException ex)
            {
                var errorMsg = $"SQL error verifying connection. Number: {ex.Number}. Message: {ex.Message}";
                _log?.Error(errorMsg);
                return Result<bool>.Failure(errorMsg);
            }
            catch (Exception ex)
            {
                var errorMsg = $"General error verifying connection: {ex.Message}";
                _log?.Error(errorMsg);
                return Result<bool>.Failure(errorMsg);
            }
        }

        /// <summary>
        /// Executes a SQL query and maps the resulting data rows into strongly-typed objects.
        /// </summary>
        /// <typeparam name="T">Type of objects to return in the list.</typeparam>
        /// <param name="sql">SQL query command text.</param>
        /// <param name="map">Delegate function mapping each record in <see cref="SqlDataReader"/> to <typeparamref name="T"/>.</param>
        /// <param name="parameters">Optional collection of command parameters.</param>
        /// <param name="commandTimeout">Command timeout in seconds (default: 30).</param>
        /// <returns><see cref="Result{T}"/> wrapping a list of mapped instances or errors encountered.</returns>
        public Result<List<T>> ExecuteQuery<T>(string sql, Func<SqlDataReader, T> map, Dictionary<string, object> parameters = null, int commandTimeout = 30)
        {
            if (string.IsNullOrWhiteSpace(sql))
            {
                return Result<List<T>>.Failure("Query SQL command cannot be empty.");
            }

            if (map == null)
            {
                return Result<List<T>>.Failure("Mapping function cannot be null.");
            }

            var results = new List<T>();
            try
            {
                var decryptedConn = DecryptConnectionString();
                using (var conn = new SqlConnection(decryptedConn))
                {
                    conn.Open();
                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.CommandTimeout = commandTimeout;

                        if (parameters != null)
                        {
                            foreach (var param in parameters)
                            {
                                cmd.Parameters.AddWithValue(param.Key, param.Value ?? DBNull.Value);
                            }
                        }

                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                results.Add(map(reader));
                            }
                        }
                    }
                }

                return Result<List<T>>.Success(results);
            }
            catch (SqlException ex)
            {
                var errorMsg = $"Database error executing query. Code: {ex.Number}. Message: {ex.Message}";
                _log?.Error(errorMsg);
                return Result<List<T>>.Failure(errorMsg);
            }
            catch (Exception ex)
            {
                var errorMsg = $"General error executing query: {ex.Message}";
                _log?.Error(errorMsg);
                return Result<List<T>>.Failure(errorMsg);
            }
        }

        private string DecryptConnectionString()
        {
            var conn = Encryption.Decrypt(_connectionString, MachineInfo.Hash(32));
            if (conn == "[Decryption Error]")
            {
                // Fallback pool in case hardware ID fluctuated slightly
                conn = Encryption.DecryptWithPool(_connectionString, MachineInfo.GetPossibleHashes(32));
            }

            return conn;
        }
    }
}
