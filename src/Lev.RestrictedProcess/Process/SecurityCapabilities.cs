namespace Lev.RestrictedProcess
{
    using System;
    using System.Runtime.InteropServices;

    /// <summary>
    /// The SECURITY_CAPABILITIES structure that turns a created process into an AppContainer.
    /// Passed through the PROC_THREAD_ATTRIBUTE_SECURITY_CAPABILITIES attribute. Leaving
    /// <see cref="Capabilities"/> empty grants the AppContainer no capabilities, so the Windows
    /// Firewall denies it network access.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct SecurityCapabilities
    {
        public IntPtr AppContainerSid;

        public IntPtr Capabilities;

        public uint CapabilityCount;

        public uint Reserved;
    }
}
