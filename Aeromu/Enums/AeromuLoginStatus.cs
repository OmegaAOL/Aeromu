using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Aeromu.Enums
{
    public enum AeromuLoginStatus
    {
        Success,
        UnknownFailure,
        Unauthorized,
        ServerError,
        BadRequest,
        TwoFactorRequired,
    }
}
