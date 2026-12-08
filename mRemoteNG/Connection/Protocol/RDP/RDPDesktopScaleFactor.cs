using System.ComponentModel;
using mRemoteNG.Resources.Language;
using mRemoteNG.Tools;

namespace mRemoteNG.Connection.Protocol.RDP
{
    public enum RDPDesktopScaleFactor
    {
        [LocalizedAttributes.LocalizedDescription(nameof(Language.Auto))]
        Auto,
        [Description("100 %")]
        Scale100,
        [Description("125 %")]
        Scale125,
        [Description("150 %")]
        Scale150,
        [Description("200 %")]
        Scale200
    }
}
