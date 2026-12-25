namespace Lev.RestrictedProcess
{
    /// <summary>
    /// Selects how network access is blocked for a sandboxed process.
    /// </summary>
    public enum NetworkIsolationMode
    {
        /// <summary>
        /// No explicit network isolation beyond the restricted token. When
        /// <see cref="RestrictedProcessOptions.BlockNetworkAccess"/> is true, it selects
        /// <see cref="AppContainer"/> (or <see cref="LowPrivilegeAppContainer"/> when
        /// <see cref="RestrictedProcessOptions.UseLowPrivilegeAppContainer"/> is true).
        /// </summary>
        None = 0,

        /// <summary>
        /// Runs the process inside an AppContainer with no network capabilities so Windows Firewall drops its
        /// sockets. Works without elevation, but cannot be combined with
        /// <see cref="RestrictedProcessOptions.UseAlternateDesktop"/>.
        /// </summary>
        AppContainer = 1,

        /// <summary>
        /// Runs the process inside a Less Privileged AppContainer (LPAC) with no network capabilities and
        /// without ALL APPLICATION PACKAGES access. Works without elevation, but cannot be combined with
        /// <see cref="RestrictedProcessOptions.UseAlternateDesktop"/>.
        /// </summary>
        LowPrivilegeAppContainer = 2,

        /// <summary>
        /// Blocks all IPv4 and IPv6 inbound and outbound network traffic for the executable at the kernel
        /// Windows Filtering Platform (WFP) ALE layer using a dynamic session that is automatically cleaned
        /// up when the run ends or the host exits. Compatible with
        /// <see cref="RestrictedProcessOptions.UseAlternateDesktop"/>, but requires administrator / WFP
        /// permissions.
        /// </summary>
        Wfp = 3,

        /// <summary>
        /// Combines kernel-level <see cref="Wfp"/> filtering with <see cref="LowPrivilegeAppContainer"/>
        /// isolation for defense-in-depth. Cannot be combined with
        /// <see cref="RestrictedProcessOptions.UseAlternateDesktop"/> and requires administrator / WFP
        /// permissions.
        /// </summary>
        Strict = 4,
    }
}
