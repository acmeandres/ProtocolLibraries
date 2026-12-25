using System;
using Axl.Base.Models;

namespace Axl.Base.Snmp.Core
{
    /// <summary>
    /// Factory for instantiating the appropriate SNMP executor based on version.
    /// Can be replaced or mocked to swap SNMP drivers without touching business logic.
    /// </summary>
    public interface ISnmpExecutorFactory
    {
        ISnmpExecutor GetExecutor(SnmpVersionType version);
    }

    public class SnmpExecutorFactory : ISnmpExecutorFactory
    {
        private readonly ISnmpExecutor _v1Executor;
        private readonly ISnmpExecutor _v2Executor;
        private readonly ISnmpExecutor _v3Executor;

        public SnmpExecutorFactory(
            ISnmpExecutor v1Executor = null,
            ISnmpExecutor v2Executor = null,
            ISnmpExecutor v3Executor = null)
        {
            _v1Executor = v1Executor ?? new SnmpV1Executor();
            _v2Executor = v2Executor ?? new SnmpV2Executor();
            _v3Executor = v3Executor ?? new SnmpV3Executor();
        }

        public ISnmpExecutor GetExecutor(SnmpVersionType version)
        {
            switch (version)
            {
                case SnmpVersionType.V1:
                    return _v1Executor;
                case SnmpVersionType.V2c:
                    return _v2Executor;
                case SnmpVersionType.V3:
                    return _v3Executor;
                default:
                    throw new NotSupportedException($"SNMP version '{version}' is not supported.");
            }
        }
    }
}
