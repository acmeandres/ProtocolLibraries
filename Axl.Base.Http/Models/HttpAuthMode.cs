using System;

namespace Axl.Base.Http.Models
{
    public enum HttpAuthMode
    {
        None = 0,
        BearerToken = 1,
        ApiKeyHeader = 2,
        AutoLogin = 3
    }
}
