namespace Lev.RestrictedProcess
{
    using System;
    using System.Runtime.InteropServices;

    /// <summary>
    /// JOBOBJECT_ASSOCIATE_COMPLETION_PORT.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct AssociateCompletionPort
    {
        public IntPtr CompletionKey;
        public IntPtr CompletionPort;
    }
}
