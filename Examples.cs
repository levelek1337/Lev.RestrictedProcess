using System;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Lev.RestrictedProcess;

public static class Examples
{
    public static void MinimalExample()
    {
        var executor = new RestrictedProcessExecutor();
        var result = executor.Execute(new ExecutionRequest(@"C:\Sandbox\untrusted.exe"));

        Console.WriteLine("Result: " + result.Type);
        Console.WriteLine("ExitCode: " + result.ExitCode);
        Console.WriteLine("Stdout: " + result.ReceivedOutput);
        Console.WriteLine("Stderr: " + result.ErrorOutput);
    }

    public static void BasicSyncExample()
    {
        var executor = new RestrictedProcessExecutor();

        var request = new ExecutionRequest(@"C:\Sandbox\untrusted.exe")
        {
            Input = "stdin data",
            CpuTimeLimit = TimeSpan.FromSeconds(2),
            WallClockLimit = TimeSpan.FromSeconds(5),
            MemoryLimitBytes = 128L * 1024 * 1024,
        };

        ProcessExecutionResult result = executor.Execute(request);

        Console.WriteLine("Result: " + result.Type);
        Console.WriteLine("ExitCode: " + result.ExitCode);
        Console.WriteLine("Stdout: " + result.ReceivedOutput);
        Console.WriteLine("Stderr: " + result.ErrorOutput);
        Console.WriteLine("CPU: " + result.TotalProcessorTime);
        Console.WriteLine("RAM: " + result.MemoryUsed + " B");
    }

    public static async Task NetworkIsolatedAsyncExample(string exePath, CancellationToken ct)
    {
        var caps = SandboxCapabilities.Probe();

        var options = new RestrictedProcessOptions
        {
            NetworkIsolationMode = caps.CanUseWfpNetworkFilter
                ? NetworkIsolationMode.Wfp
                : NetworkIsolationMode.LowPrivilegeAppContainer,
            UseAlternateDesktop = caps.CanUseWfpNetworkFilter,
            EnforceProxyBlackhole = true,
            Mitigations2 = ProcessMitigations2.FsctlSystemCallDisable,
            MaxDiskWriteBytes = 10L * 1024 * 1024,
        };

        var executor = new RestrictedProcessExecutor(
            options,
            warning => Console.WriteLine("[WARN] " + warning));

        var request = new ExecutionRequest(exePath)
        {
            Arguments = new[] { "--arg1", "value with spaces" },
            CpuTimeLimit = TimeSpan.FromSeconds(2),
            MemoryLimitBytes = 256L * 1024 * 1024,
        };

        ProcessExecutionResult result = await executor.ExecuteAsync(request, ct);
        Console.WriteLine(result.Type + " | ExitCode=" + result.ExitCode);
    }

    public static void AllOptionsExample(string exePath)
    {
        // Every option below is shown with its default value.
        // You only need to set the ones you want to change.
        var options = new RestrictedProcessOptions
        {
            // Token, integrity & isolation (enabled by default)
            TokenLevel = TokenLevel.Restricted,                     // default (auto)
            IntegrityLevel = IntegrityLevel.Low,                    // default (auto)
            LockdownTokenDefaultDacl = true,                        // default (auto)
            HardenTokenIntegrityPolicy = true,                      // default (auto)
            DisallowChildProcesses = true,                          // default (auto)
            RestrictInheritedHandles = true,                        // default (auto)
            Mitigations = ProcessMitigations.Default,               // default (auto)
            Mitigations2 = ProcessMitigations2.None,                // default (off; e.g. FsctlSystemCallDisable)
            UseAlternateDesktop = true,                             // default (auto; set false for embedded UI / LPAC)
            UseAlternateWindowStation = false,                      // default (off)
            AllowEmbeddedUi = false,                                // default (off; set true for SetParent WinForms UI)
            ScrubEnvironment = true,                                // default (auto)

            // Network isolation
            NetworkIsolationMode = NetworkIsolationMode.None,       // default (None, AppContainer, LowPrivilegeAppContainer, Wfp, Strict)
            BlockNetworkAccess = false,                             // default (used when NetworkIsolationMode is None)
            UseLowPrivilegeAppContainer = false,                    // default (used with BlockNetworkAccess = true)
            EnforceProxyBlackhole = true,                           // default (auto when network isolation is enabled)
            AppContainerProfileName = "Lev.RestrictedProcess.Sandbox", // default (auto)

            // Resource limits, priority & IO
            ActiveProcessLimit = 1,                                 // default (auto)
            PriorityClass = ProcessPriorityClass.High,              // default (auto)
            ProcessorAffinityMask = null,                           // default (unrestricted)
            CpuRateLimitPercent = null,                             // default (unrestricted, 1-100)
            MemoryMetric = MemoryMetric.PeakCommit,                 // default (auto)
            JobLimitsMultiplier = 2.0,                              // default (auto, >= 1)
            WallClockWaitMultiplier = 1.5,                          // default (auto, >= 1)
            MaxOutputSize = 64L * 1024 * 1024,                      // default (auto, 0 = unlimited)
            MaxErrorSize = 16L * 1024 * 1024,                       // default (auto, 0 = unlimited)
            MaxDiskWriteBytes = null,                               // default (unlimited)
            OutputDrainTimeout = TimeSpan.FromSeconds(10),          // default (auto)
            TreatNonZeroExitCodeAsRunTimeError = true,              // default (auto)
            Encoding = null,                                        // default (system ANSI; use new UTF8Encoding(false) for UTF-8)
            WorkingDirectory = null,                                // default (executable directory)
        };

        // Read-only collection properties (empty by default):
        options.AdditionalEnvironmentVariables["MY_VAR"] = "value";
        options.ReadableDirectories.Add(@"C:\Sandbox\ReadOnly");    // AppContainer / LPAC read-only access
        options.WritableDirectories.Add(@"C:\Sandbox\Output");      // used with TokenLevel.WriteRestricted

        var request = new ExecutionRequest(exePath)
        {
            Arguments = new[] { "--flag", "value with spaces" },    // default: null
            Input = string.Empty,                                   // default: ""
            CpuTimeLimit = null,                                    // default: null (unlimited)
            WallClockLimit = null,                                  // default: null (CpuTimeLimit * WallClockWaitMultiplier)
            MemoryLimitBytes = null,                                // default: null (unlimited)
            WorkingDirectory = null,                                // default: null (options.WorkingDirectory or exe dir)
        };

        var executor = new RestrictedProcessExecutor(options, warning => Console.WriteLine("[WARN] " + warning));
        ProcessExecutionResult result = executor.Execute(request);
        Console.WriteLine(result.Type + " | ExitCode=" + result.ExitCode);
    }
}
