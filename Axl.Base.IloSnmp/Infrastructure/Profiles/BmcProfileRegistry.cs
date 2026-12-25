using System;
using System.Collections.Generic;
using Axl.Base.Models;

namespace Axl.Base.IloSnmp.Infrastructure.Profiles
{
    /// <summary>
    /// Registro y fábrica de perfiles BMC (HPE iLO, Dell iDRAC, Lenovo XCC, etc.).
    /// Permite extender fácilmente soporte para nuevas marcas sin alterar la lógica de transporte SNMP.
    /// </summary>
    public class BmcProfileRegistry
    {
        private readonly List<IBmcVendorProfile> _profiles;
        private readonly IBmcVendorProfile _genericFallback;

        public BmcProfileRegistry()
        {
            _genericFallback = new GenericBmcProfile();
            _profiles = new List<IBmcVendorProfile>
            {
                new HpeIloProfile(),
                new DellIdracProfile(),
                new LenovoXccProfile()
            };
        }

        public void RegisterProfile(IBmcVendorProfile profile)
        {
            if (profile != null && !_profiles.Contains(profile))
            {
                _profiles.Insert(0, profile); // Nuevos perfiles tienen prioridad
            }
        }

        public IBmcVendorProfile ResolveProfile(string sysObjectId, string sysDescr)
        {
            foreach (var profile in _profiles)
            {
                if (profile.Matches(sysObjectId, sysDescr))
                {
                    return profile;
                }
            }

            return _genericFallback;
        }

        public IEnumerable<IBmcVendorProfile> GetAllProfiles()
        {
            return _profiles;
        }
    }
}
