namespace Lev.RestrictedProcess
{
    using System.Runtime.InteropServices;

    /// <summary>
    /// JOBOBJECT_BASIC_ACCOUNTING_INFORMATION. The times cover every process ever associated with the
    /// job, including ones that have already exited, which makes this a strictly better source of
    /// processor time than GetProcessTimes on the root process alone.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct BasicAccountingInformation
    {
        public long TotalUserTime;
        public long TotalKernelTime;
        public long ThisPeriodTotalUserTime;
        public long ThisPeriodTotalKernelTime;
        public uint TotalPageFaultCount;
        public uint TotalProcesses;
        public uint ActiveProcesses;
        public uint TotalTerminatedProcesses;
    }
}
