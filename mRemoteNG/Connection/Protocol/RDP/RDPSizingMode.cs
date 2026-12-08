using System.ComponentModel;
using mRemoteNG.Tools;
using mRemoteNG.Resources.Language;

namespace mRemoteNG.Connection.Protocol.RDP
{
    public enum RDPSizingMode
    {
        [LocalizedAttributes.LocalizedDescription(nameof(Language.None))]
        None,

        [LocalizedAttributes.LocalizedDescription(nameof(Language.SmartSize))]
        SmartSize,

        [LocalizedAttributes.LocalizedDescription(nameof(Language.SmartSizeAspectRatio))]
        SmartSizeAspect
    }
}
