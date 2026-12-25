namespace Lev.RestrictedProcess
{
    using System;
    using System.Diagnostics;
    using System.IO;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;

    using DiagnosticsProcess = System.Diagnostics.Process;

    /// <summary>
    /// Runs a program with a plain <see cref="System.Diagnostics.Process"/>, with no sandbox at all.
    /// <para>
    /// This is a convenience for trusted programs and for comparing against the sandboxed path. It applies
    /// the time limit and captures output, but it enforces <em>no</em> memory limit, no privilege
    /// reduction and no isolation: never point it at code you do not trust.
    /// </para>
    /// </summary>
    public sealed class StandardProcessExecutor : IExecutor
    {
        private readonly Action<string> log;
        private readonly RestrictedProcessOptions options;

        /// <summary>
        /// Initializes a new instance of the <see cref="StandardProcessExecutor"/> class.
        /// </summary>
        /// <param name="log">An optional callback for diagnostic warnings.</param>
        public StandardProcessExecutor(Action<string> log = null)
            : this(new RestrictedProcessOptions(), log)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="StandardProcessExecutor"/> class.
        /// </summary>
        /// <param name="options">Options; only the output caps, encoding, working directory and time
        /// multiplier are honoured here.</param>
        /// <param name="log">An optional callback for diagnostic warnings.</param>
        public StandardProcessExecutor(RestrictedProcessOptions options, Action<string> log = null)
        {
            this.options = options ?? throw new ArgumentNullException(nameof(options));
            this.log = log;
        }

        /// <inheritdoc/>
        public ProcessExecutionResult Execute(ExecutionRequest request)
        {
            return this.ExecuteAsync(request, CancellationToken.None).GetAwaiter().GetResult();
        }

        /// <inheritdoc/>
        public async Task<ProcessExecutionResult> ExecuteAsync(ExecutionRequest request, CancellationToken cancellationToken = default)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            var result = new ProcessExecutionResult();
            var startInfo = new ProcessStartInfo(request.FileName)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = request.WorkingDirectory
                                   ?? this.options.WorkingDirectory
                                   ?? Path.GetDirectoryName(Path.GetFullPath(request.FileName))
                                   ?? string.Empty,
            };

            if (request.Arguments != null && request.Arguments.Count > 0)
            {
                startInfo.Arguments = CommandLine.BuildArguments(request.Arguments);
            }

            if (this.options.Encoding != null)
            {
                startInfo.StandardOutputEncoding = this.options.Encoding;
                startInfo.StandardErrorEncoding = this.options.Encoding;
            }

            var deadlineReached = false;
            var cancelled = false;

            using (var process = new DiagnosticsProcess { StartInfo = startInfo })
            {
                if (!process.Start())
                {
                    throw new SandboxException("Could not start " + request.FileName + ".");
                }

                using (var sampler = new MemorySampler(process))
                {
                    var outputTask = ReadBoundedAsync(process.StandardOutput, this.options.MaxOutputSize, () => Kill(process));
                    var errorTask = ReadBoundedAsync(process.StandardError, this.options.MaxErrorSize, () => Kill(process));
                    var inputTask = WriteInputAsync(process, request.Input);

                    var wallClockLimit = this.ResolveWallClockLimit(request);

                    try
                    {
                        if (wallClockLimit.HasValue)
                        {
                            using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
                            {
                                deadline.CancelAfter(wallClockLimit.Value);
                                try
                                {
                                    await WaitForExitAsync(process, deadline.Token).ConfigureAwait(false);
                                }
                                catch (OperationCanceledException)
                                {
                                    deadlineReached = !cancellationToken.IsCancellationRequested;
                                    cancelled = cancellationToken.IsCancellationRequested;
                                    Kill(process);
                                }
                            }
                        }
                        else
                        {
                            await WaitForExitAsync(process, cancellationToken).ConfigureAwait(false);
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        cancelled = true;
                        Kill(process);
                    }

                    // WaitForExitAsync returns once the process object signals; give the redirected streams the
                    // chance to reach end of file before reading what they captured.
                    sampler.Stop();

                    var readers = Task.WhenAll(outputTask, errorTask, inputTask);
                    if (await Task.WhenAny(readers, Task.Delay(this.options.OutputDrainTimeout)).ConfigureAwait(false) != readers)
                    {
                        this.log?.Invoke("Standard IO did not reach end of file within " + this.options.OutputDrainTimeout + ".");
                    }

                    var output = outputTask.Status == TaskStatus.RanToCompletion ? outputTask.Result : (string.Empty, false);
                    var error = errorTask.Status == TaskStatus.RanToCompletion ? errorTask.Result : (string.Empty, false);

                    result.ReceivedOutput = output.Item1;
                    result.OutputTruncated = output.Item2;
                    result.ErrorOutput = error.Item1;
                    result.ErrorTruncated = error.Item2;

                    result.PeakWorkingSetBytes = sampler.PeakWorkingSetBytes;
                    result.PeakCommitBytes = sampler.PeakCommitBytes;
                    result.ExitCode = process.HasExited ? process.ExitCode : -1;
                    result.TimeWorked = process.HasExited ? process.ExitTime - process.StartTime : TimeSpan.Zero;
                    result.UserProcessorTime = SafeRead(() => process.UserProcessorTime);
                    result.PrivilegedProcessorTime = SafeRead(() => process.PrivilegedProcessorTime);
                }
            }

            result.MemoryUsed = this.options.MemoryMetric == MemoryMetric.PeakWorkingSet
                ? result.PeakWorkingSetBytes
                : Math.Max(result.PeakCommitBytes, result.PeakWorkingSetBytes);

            ExecutionResultClassifier.Classify(
                result, request, this.options, deadlineReached, cancelled, false);
            return result;
        }

        private static void Kill(DiagnosticsProcess process)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill();
                }
            }
            catch (InvalidOperationException)
            {
            }
            catch (System.ComponentModel.Win32Exception)
            {
            }
        }

        private static T SafeRead<T>(Func<T> read)
        {
            try
            {
                return read();
            }
            catch (InvalidOperationException)
            {
                return default(T);
            }
            catch (System.ComponentModel.Win32Exception)
            {
                return default(T);
            }
        }

        private static Task WaitForExitAsync(DiagnosticsProcess process, CancellationToken cancellationToken)
        {
            if (process.HasExited)
            {
                return Task.CompletedTask;
            }

            var tcs = new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously);
            EventHandler handler = null;
            handler = (sender, args) =>
            {
                process.Exited -= handler;
                tcs.TrySetResult(null);
            };

            process.EnableRaisingEvents = true;
            process.Exited += handler;

            if (process.HasExited)
            {
                process.Exited -= handler;
                tcs.TrySetResult(null);
                return tcs.Task;
            }

            if (!cancellationToken.CanBeCanceled)
            {
                return tcs.Task;
            }

            var registration = cancellationToken.Register(() =>
            {
                process.Exited -= handler;
                tcs.TrySetCanceled(cancellationToken);
            });

            return tcs.Task.ContinueWith(
                t =>
                {
                    registration.Dispose();
                    return t;
                },
                TaskScheduler.Default).Unwrap();
        }

        private static async Task<(string Text, bool Truncated)> ReadBoundedAsync(
            StreamReader reader, long maxCharacters, Action onTruncated)
        {
            var builder = new StringBuilder();
            var buffer = new char[8192];
            var truncated = false;

            try
            {
                int read;
                while ((read = await reader.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false)) > 0)
                {
                    if (truncated)
                    {
                        continue;
                    }

                    if (maxCharacters > 0 && builder.Length + read > maxCharacters)
                    {
                        builder.Append(buffer, 0, (int)(maxCharacters - builder.Length));
                        truncated = true;

                        // Without this the program keeps writing into the void until the wall-clock
                        // deadline, and the run is reported as a time limit rather than an output limit.
                        onTruncated();
                        continue;
                    }

                    builder.Append(buffer, 0, read);
                }
            }
            catch (IOException)
            {
            }
            catch (ObjectDisposedException)
            {
            }

            return (builder.ToString(), truncated);
        }

        private static async Task WriteInputAsync(DiagnosticsProcess process, string input)
        {
            try
            {
                await process.StandardInput.WriteLineAsync(input ?? string.Empty).ConfigureAwait(false);
                await process.StandardInput.FlushAsync().ConfigureAwait(false);
            }
            catch (IOException)
            {
            }
            catch (ObjectDisposedException)
            {
            }
            finally
            {
                try
                {
                    process.StandardInput.Close();
                }
                catch (IOException)
                {
                }
                catch (ObjectDisposedException)
                {
                }
            }
        }

        private TimeSpan? ResolveWallClockLimit(ExecutionRequest request)
        {
            if (request.WallClockLimit.HasValue)
            {
                return request.WallClockLimit;
            }

            if (!request.CpuTimeLimit.HasValue)
            {
                return null;
            }

            return TimeSpan.FromMilliseconds(
                request.CpuTimeLimit.Value.TotalMilliseconds * Math.Max(1.0, this.options.WallClockWaitMultiplier));
        }
    }
}
