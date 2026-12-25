using System;
using Axl.Base.Models;

namespace Axl.Base.Wmi.Core
{
    public interface IWmiExecutorFactory
    {
        IWmiExecutor GetExecutor(WmiRequest request);
    }

    public class WmiExecutorFactory : IWmiExecutorFactory
    {
        private readonly IWmiExecutor _defaultExecutor;

        public WmiExecutorFactory(IWmiExecutor defaultExecutor = null)
        {
            _defaultExecutor = defaultExecutor ?? new DcomWmiExecutor();
        }

        public IWmiExecutor GetExecutor(WmiRequest request)
        {
            return _defaultExecutor;
        }
    }
}
