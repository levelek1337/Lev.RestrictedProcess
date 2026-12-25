namespace Lev.RestrictedProcess
{
    using System;
    using System.Runtime.InteropServices;

    /// <summary>
    /// Installs kernel-level Windows Filtering Platform (WFP) block filters for a specific executable
    /// inside a dynamic WFP session (<c>FWPM_SESSION_FLAG_DYNAMIC</c>). Because the session is dynamic,
    /// all filters are automatically removed by the kernel when the handle is closed or if the host
    /// process terminates unexpectedly.
    /// </summary>
    internal sealed class WfpNetworkFilter : IDisposable
    {
        private const uint RpcCAuthnWinnt = 10;
        private const uint FwpmSessionFlagDynamic = 0x00000001;
        private const uint FwpActionBlock = 0x00001001;
        private const uint FwpMatchEqual = 0;
        private const uint FwpByteBlobType = 12;

        private static readonly Guid FwpmLayerAleAuthConnectV4 = new Guid("c38d57d1-05a7-4c33-904f-7fbceee60e82");
        private static readonly Guid FwpmLayerAleAuthConnectV6 = new Guid("4a72393b-319f-44bc-84c3-ba54dcb3b6b4");
        private static readonly Guid FwpmLayerAleAuthRecvAcceptV4 = new Guid("e1cd9fe7-f4b5-4273-96c0-592e487b8650");
        private static readonly Guid FwpmLayerAleAuthRecvAcceptV6 = new Guid("a3b42c97-9f04-4672-b87e-cee9c483257f");
        private static readonly Guid FwpmConditionAleAppId = new Guid("d78e1e87-8644-4ea5-9437-d809ecefc971");

        private IntPtr engineHandle;

        public WfpNetworkFilter(string executablePath)
        {
            if (string.IsNullOrEmpty(executablePath))
            {
                throw new ArgumentNullException(nameof(executablePath));
            }

            var session = new FwpmSession0
            {
                Flags = FwpmSessionFlagDynamic,
                DisplayData = new FwpmDisplayData0
                {
                    Name = "Lev.RestrictedProcess.WfpSession",
                    Description = "Dynamic network block session for sandboxed process",
                },
            };

            var status = FwpmEngineOpen0(null, RpcCAuthnWinnt, IntPtr.Zero, ref session, out this.engineHandle);
            if (status != 0)
            {
                throw SandboxException.FromWin32Error(
                    SandboxStep.ConfigureNetworkFilter,
                    unchecked((int)status),
                    "FwpmEngineOpen0");
            }

            var appId = IntPtr.Zero;
            try
            {
                status = FwpmGetAppIdFromFileName0(executablePath, out appId);
                if (status != 0)
                {
                    throw SandboxException.FromWin32Error(
                        SandboxStep.ConfigureNetworkFilter,
                        unchecked((int)status),
                        "FwpmGetAppIdFromFileName0");
                }

                AddBlockFilter(this.engineHandle, FwpmLayerAleAuthConnectV4, appId, "Lev.RestrictedProcess.BlockOutboundV4");
                AddBlockFilter(this.engineHandle, FwpmLayerAleAuthConnectV6, appId, "Lev.RestrictedProcess.BlockOutboundV6");
                AddBlockFilter(this.engineHandle, FwpmLayerAleAuthRecvAcceptV4, appId, "Lev.RestrictedProcess.BlockInboundV4");
                AddBlockFilter(this.engineHandle, FwpmLayerAleAuthRecvAcceptV6, appId, "Lev.RestrictedProcess.BlockInboundV6");
            }
            catch
            {
                this.Dispose();
                throw;
            }
            finally
            {
                if (appId != IntPtr.Zero)
                {
                    FwpmFreeMemory0(ref appId);
                }
            }
        }

        public static bool IsSupported()
        {
            try
            {
                using (var identity = System.Security.Principal.WindowsIdentity.GetCurrent())
                {
                    if (!new System.Security.Principal.WindowsPrincipal(identity)
                        .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator))
                    {
                        return false;
                    }
                }
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }

            var session = new FwpmSession0
            {
                Flags = FwpmSessionFlagDynamic,
            };

            var handle = IntPtr.Zero;
            try
            {
                var status = FwpmEngineOpen0(null, RpcCAuthnWinnt, IntPtr.Zero, ref session, out handle);
                if (status == 0 && handle != IntPtr.Zero)
                {
                    FwpmEngineClose0(handle);
                    return true;
                }

                return false;
            }
            catch (DllNotFoundException)
            {
                return false;
            }
            catch (EntryPointNotFoundException)
            {
                return false;
            }
        }

        public void Dispose()
        {
            if (this.engineHandle != IntPtr.Zero)
            {
                FwpmEngineClose0(this.engineHandle);
                this.engineHandle = IntPtr.Zero;
            }
        }

        private static void AddBlockFilter(IntPtr engineHandle, Guid layerKey, IntPtr appIdBlob, string filterName)
        {
            var condition = new FwpmFilterCondition0
            {
                FieldKey = FwpmConditionAleAppId,
                MatchType = FwpMatchEqual,
                ConditionValue = new FwpValue0
                {
                    Type = FwpByteBlobType,
                    Value = new FwpValueUnion { Ptr = appIdBlob },
                },
            };

            var conditionPtr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(FwpmFilterCondition0)));
            try
            {
                Marshal.StructureToPtr(condition, conditionPtr, false);

                var filter = new FwpmFilter0
                {
                    DisplayData = new FwpmDisplayData0
                    {
                        Name = filterName,
                        Description = "Blocks all network traffic for the sandboxed process",
                    },
                    LayerKey = layerKey,
                    NumFilterConditions = 1,
                    FilterCondition = conditionPtr,
                    Action = new FwpmAction0 { Type = FwpActionBlock },
                };

                var status = FwpmFilterAdd0(engineHandle, ref filter, IntPtr.Zero, out _);
                if (status != 0)
                {
                    throw SandboxException.FromWin32Error(
                        SandboxStep.ConfigureNetworkFilter,
                        unchecked((int)status),
                        filterName);
                }
            }
            finally
            {
                Marshal.FreeHGlobal(conditionPtr);
            }
        }

        [DllImport("fwpuclnt.dll", CharSet = CharSet.Unicode)]
        private static extern uint FwpmEngineOpen0(
            string serverName,
            uint authnService,
            IntPtr authIdentity,
            ref FwpmSession0 session,
            out IntPtr engineHandle);

        [DllImport("fwpuclnt.dll")]
        private static extern uint FwpmEngineClose0(IntPtr engineHandle);

        [DllImport("fwpuclnt.dll", CharSet = CharSet.Unicode)]
        private static extern uint FwpmGetAppIdFromFileName0(string fileName, out IntPtr appId);

        [DllImport("fwpuclnt.dll")]
        private static extern void FwpmFreeMemory0(ref IntPtr p);

        [DllImport("fwpuclnt.dll")]
        private static extern uint FwpmFilterAdd0(
            IntPtr engineHandle,
            ref FwpmFilter0 filter,
            IntPtr sd,
            out ulong id);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct FwpmDisplayData0
        {
            public string Name;
            public string Description;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct FwpmSession0
        {
            public Guid SessionKey;
            public FwpmDisplayData0 DisplayData;
            public uint Flags;
            public uint TxnWaitTimeoutInMSec;
            public uint ProcessId;
            public IntPtr Sid;
            public IntPtr Username;
            public int KernelMode;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct FwpByteBlob
        {
            public uint Size;
            public IntPtr Data;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct FwpValueUnion
        {
            [FieldOffset(0)]
            public byte Uint8;

            [FieldOffset(0)]
            public ulong Uint64;

            [FieldOffset(0)]
            public IntPtr Ptr;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct FwpValue0
        {
            public uint Type;
            public FwpValueUnion Value;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct FwpmFilterCondition0
        {
            public Guid FieldKey;
            public uint MatchType;
            public FwpValue0 ConditionValue;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct FwpmAction0
        {
            public uint Type;
            public Guid FilterType;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct FwpmFilter0
        {
            public Guid FilterKey;
            public FwpmDisplayData0 DisplayData;
            public uint Flags;
            public IntPtr ProviderKey;
            public FwpByteBlob ProviderData;
            public Guid LayerKey;
            public Guid SubLayerKey;
            public FwpValue0 Weight;
            public uint NumFilterConditions;
            public IntPtr FilterCondition;
            public FwpmAction0 Action;
            public Guid ProviderContextKey;
            public IntPtr Reserved;
            public ulong FilterId;
            public FwpValue0 EffectiveWeight;
        }
    }
}
