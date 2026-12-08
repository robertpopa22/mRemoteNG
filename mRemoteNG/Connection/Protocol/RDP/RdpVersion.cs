using mRemoteNG.Resources.Language;
using mRemoteNG.Tools;

namespace mRemoteNG.Connection.Protocol.RDP
{
    public enum RdpVersion
    {
        Rdc6,
        Rdc7,
        Rdc8,
        Rdc9,
        Rdc10,
        Rdc11,
        //Rdc12,
        [LocalizedAttributes.LocalizedDescription(nameof(Language.RdpVersionHighest))]
        Highest = 1000
    }
}
