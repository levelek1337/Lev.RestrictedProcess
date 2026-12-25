namespace Lev.RestrictedProcess
{
    using System.Runtime.InteropServices;

    /// <summary>
    /// JOBOBJECT_BASIC_AND_IO_ACCOUNTING_INFORMATION.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct BasicAndIoAccountingInformation
    {
        public BasicAccountingInformation BasicInfo;
        public IoCounters IoInfo;
    }
}
