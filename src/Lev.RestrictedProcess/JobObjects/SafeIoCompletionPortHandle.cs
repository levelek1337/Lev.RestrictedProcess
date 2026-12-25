namespace Lev.RestrictedProcess
{
    using Microsoft.Win32.SafeHandles;

    internal sealed class SafeIoCompletionPortHandle : SafeHandleZeroOrMinusOneIsInvalid
    {
        internal SafeIoCompletionPortHandle()
            : base(true)
        {
        }

        protected override bool ReleaseHandle()
        {
            return NativeMethods.CloseHandle(this.handle);
        }
    }
}
