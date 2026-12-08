using mRemoteNG.Resources.Language;
using mRemoteNG.Tools;

namespace mRemoteNG.Connection
{
    /// <summary>
    /// Determines which address field is used as the primary connection target.
    /// </summary>
    public enum ConnectionAddressPrimary
    {
        /// <summary>Use the Hostname field (default, backward-compatible).</summary>
        [LocalizedAttributes.LocalizedDescription(nameof(Language.PrimaryAddressHostname))]
        Hostname = 0,

        /// <summary>Use the dedicated IP Address field instead of Hostname.</summary>
        [LocalizedAttributes.LocalizedDescription(nameof(Language.IpAddress))]
        IPAddress = 1
    }
}
