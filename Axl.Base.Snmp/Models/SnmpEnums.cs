using System;

namespace Axl.Base.Models
{
    public enum SnmpVersionType
    {
        V1 = 1,
        V2c = 2,
        V3 = 3
    }

    public enum SnmpOperationType
    {
        Get = 0,
        Walk = 1
    }

    public enum SnmpAuthProtocol
    {
        None = 0,
        MD5 = 1,
        SHA1 = 2
    }

    public enum SnmpPrivProtocol
    {
        None = 0,
        DES = 1,
        AES128 = 2,
        AES192 = 3,
        AES256 = 4
    }
}
