namespace Lev.RestrictedProcess
{
    using System.Runtime.InteropServices;

    /// <summary>
    /// SERVICE_STATUS.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct ServiceStatus
    {
        public uint ServiceType;
        public uint CurrentState;
        public uint ControlsAccepted;
        public uint Win32ExitCode;
        public uint ServiceSpecificExitCode;
        public uint CheckPoint;
        public uint WaitHint;
    }
}
