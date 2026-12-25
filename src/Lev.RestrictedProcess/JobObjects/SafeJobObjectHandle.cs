namespace Lev.RestrictedProcess
{
    using Microsoft.Win32.SafeHandles;

    internal sealed class SafeJobObjectHandle : SafeHandleZeroOrMinusOneIsInvalid
    {
        internal SafeJobObjectHandle()
            : base(true)
        {
        }

        protected override bool ReleaseHandle()
        {
            return NativeMethods.CloseHandle(this.handle);
        }
    }
}
