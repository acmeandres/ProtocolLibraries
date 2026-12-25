using System;
using System.Reflection;
using Axl.Base.Interfaces;
using Axl.Base.Models;

namespace Axl.Base.Factories
{
    /// <summary>
    /// Factory for creating ISql and SqlCtr database engine instances dynamically
    /// across SQL Server, MySQL, PostgreSQL, and SQLite, with zero tight coupling.
    /// </summary>
    public static class DbFactory
    {
        public static ISql Create(DatabaseEngineType engine, string connectionString, string instanceName = null, int timeoutSec = 30)
        {
            string name = string.IsNullOrEmpty(instanceName) ? engine.ToString() : instanceName;
            string resolvedConn = DbConnectionBuilder.ResolveConnectionString(connectionString);

            switch (engine)
            {
                case DatabaseEngineType.SqlServer:
                    return CreateInstance<ISql>(
                        "Axl.Base.Database.MSSQL",
                        "Axl.Base.Database.msSQL.MsSQL",
                        resolvedConn, name, timeoutSec);

                case DatabaseEngineType.MySql:
                    return CreateInstance<ISql>(
                        "Axl.Base.Database.MySQL",
                        "Axl.Base.Database.MySQL.MySQL",
                        resolvedConn, name, timeoutSec);

                case DatabaseEngineType.PostgreSql:
                    return CreateInstance<ISql>(
                        "Axl.Base.Database.Postgres",
                        "Axl.Base.Database.Postgres.Postgres",
                        resolvedConn, name, timeoutSec);

                case DatabaseEngineType.Sqlite:
                    // SQLite en la solución opera como un almacén key-value sobre settings.db
                    throw new NotSupportedException("SQLite in Axl.Base provides key-value storage via SQLiteService. Use Axl.Base.Database.SQLite.Services.SQLiteService directly.");

                default:
                    throw new NotSupportedException($"Database engine '{engine}' is not supported.");
            }
        }

        public static ISql Create(DbConnectionBuilder builder, string instanceName = null)
        {
            if (builder == null) throw new ArgumentNullException(nameof(builder));
            return Create(builder.Engine, builder.Build(), instanceName);
        }

        public static SqlCtr CreateContainer(DatabaseEngineType engine, string connectionString, string instanceName = null, int timeoutSec = 30)
        {
            var sql = Create(engine, connectionString, instanceName, timeoutSec);
            var check = sql as ICheckable;
            return new SqlCtr(sql, check);
        }

        public static SqlCtr CreateContainer(DbConnectionBuilder builder, string instanceName = null)
        {
            if (builder == null) throw new ArgumentNullException(nameof(builder));
            return CreateContainer(builder.Engine, builder.Build(), instanceName);
        }

        private static T CreateInstance<T>(string assemblyName, string typeName, params object[] args)
        {
            try
            {
                // 1. Intenta cargar el tipo si el assembly ya está en el AppDomain
                var type = Type.GetType($"{typeName}, {assemblyName}");

                // 2. Si no se encuentra, carga el Assembly explícitamente
                if (type == null)
                {
                    var asm = Assembly.Load(assemblyName);
                    if (asm != null)
                    {
                        type = asm.GetType(typeName);
                    }
                }

                if (type == null)
                {
                    throw new DllNotFoundException($"Could not load type '{typeName}' from assembly '{assemblyName}'. Ensure the package/project is referenced.");
                }

                return (T)Activator.CreateInstance(type, args);
            }
            catch (TargetInvocationException ex)
            {
                throw ex.InnerException ?? ex;
            }
        }
    }
}
