using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Axl.Base.Interfaces;
using Axl.Base.Models;
using Axl.Base.Statics;
using Axl.Base.Wmi.Core;

namespace Axl.Base.Wmi.Services
{
    /// <summary>
    /// Thread-safe WMI service with Builder + Factory pattern support,
    /// traffic control, and backward compatibility.
    /// </summary>
    public class WmiService : IWmiService
    {
        private readonly int _delayms = 5;
        private readonly IWmiExecutorFactory _executorFactory;

        public WmiService(IWmiExecutorFactory executorFactory = null)
        {
            _executorFactory = executorFactory ?? new WmiExecutorFactory();
        }

        #region --- Modern Builder + Factory Execution ---

        public List<Dictionary<string, string>> Execute(WmiRequest request, out string error)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            error = string.Empty;
            var results = new List<Dictionary<string, string>>();

            bool lockAcquired = TrafficControl.StartExclusiveHeavy(request.DeviceId);
            try
            {
                if (!lockAcquired)
                {
                    error = $"[BLOCK] Equip {request.DeviceId} is busy (WMI). Lock timeout.";
                    return results;
                }

                var executor = _executorFactory.GetExecutor(request);
                return executor.Execute(request, out error);
            }
            catch (Exception ex)
            {
                error = $"[ERROR(WMI)] Execution error on {request.Host}: {ex.Message}";
                return results;
            }
            finally
            {
                if (lockAcquired)
                {
                    Thread.Sleep(_delayms);
                    TrafficControl.StopExclusiveHeavy(request.DeviceId);
                }
            }
        }

        public Task<Result<List<Dictionary<string, string>>>> ExecuteAsync(WmiRequest request, CancellationToken cancellationToken = default)
        {
            return Task.Factory.StartNew(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                string error;
                var data = Execute(request, out error);
                cancellationToken.ThrowIfCancellationRequested();

                if (!string.IsNullOrEmpty(error))
                {
                    return Result<List<Dictionary<string, string>>>.Failure(error);
                }
                return Result<List<Dictionary<string, string>>>.Success(data);
            }, cancellationToken);
        }

        #endregion

        #region --- Legacy Methods (IWmiService Implementation via Builder) ---

        public List<Dictionary<string, string>> Read(string deviceId, string ip, string user, string password, WmiQuery wma, out string error, int port = 0)
        {
            if (wma == null) throw new ArgumentNullException(nameof(wma));

            var builder = WmiRequestBuilder.Create()
                .WithDevice(deviceId)
                .WithTarget(ip, port)
                .WithCredentials(user, password)
                .WithNamespace(wma.Nmspace)
                .FromClass(wma.CLspace);

            if (wma.Queries != null)
            {
                foreach (var q in wma.Queries)
                {
                    builder.Select(q.Value, q.Key);
                }
            }

            var request = builder.Build();
            return Execute(request, out error);
        }

        #endregion
    }
}
