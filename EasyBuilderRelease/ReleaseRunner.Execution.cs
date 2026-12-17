using System.Diagnostics;
using System.Text;

namespace EasyBuilderRelease;

internal sealed partial class ReleaseRunner
{
    public async Task<ReleaseRunResult> RunAsync(
        ReleaseItem item,
        string logsDirectory,
        Action<string> writeItemLog,
        Action<string> writeSummaryLog,
        CancellationToken cancellationToken = default,
        ReleaseRunOptions? options = null)
    {
        options ??= new ReleaseRunOptions();
        var stopwatch = Stopwatch.StartNew();
        var logFile = Path.Combine(logsDirectory, item.Kind.LogFileName());
        var exitCode = -1;
        var timedOut = false;
        var cancelled = false;
        var cleanupFailed = false;
        string? error = null;
        var commandText = "";
        item.Status = "Executando";
        item.StartedAt = DateTimeOffset.Now;
        item.LastHeartbeatAt = item.StartedAt;
        item.LastOutputAt = null;
        item.FinishedAt = null;
        item.ProcessId = null;
        item.NoOutputWarning = false;
        item.Message = null;

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            Directory.CreateDirectory(item.OutputDirectory);
            Directory.CreateDirectory(logsDirectory);
            await using var writer = new StreamWriter(logFile, false, new UTF8Encoding(false));
            var writerLock = new object();
            var flushStopwatch = Stopwatch.StartNew();
            void WriteLine(string text, bool flush = false)
            {
                var line = $"[{DateTime.Now:HH:mm:ss}] {text}";
                lock (writerLock)
                {
                    writer.WriteLine(line);
                    if (flush || flushStopwatch.ElapsedMilliseconds >= 1000)
                    {
                        writer.Flush();
                        flushStopwatch.Restart();
                    }
                    writeItemLog(line);
                }
            }

            var projectFile = ResolvePublishProject(item);
            var validation = ValidateProject(item.Kind, projectFile);
            if (!validation.IsValid)
            {
                throw new InvalidDataException(validation.Message);
            }

            var arguments = item.Kind.BuildDotnetArguments(projectFile, item.OutputDirectory);
            commandText = arguments.ToCommandText();
            WriteLine(commandText, true);
            writeSummaryLog($"{item.DisplayName}: iniciado; limite {options.TimeoutFor(item.Kind).TotalMinutes:F0} min.");
            var startInfo = new ProcessStartInfo
            {
                FileName = "dotnet",
                WorkingDirectory = Path.GetDirectoryName(projectFile) ?? Environment.CurrentDirectory,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            foreach (var argument in arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            using var process = new Process { StartInfo = startInfo };
            using var runCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            runCancellation.CancelAfter(options.TimeoutFor(item.Kind));
            var token = runCancellation.Token;
            long lastOutputTicks = 0;
            Task[] pending = [];
            var started = false;
            try
            {
                token.ThrowIfCancellationRequested();
                started = process.Start();
                if (!started)
                {
                    throw new InvalidOperationException("Nao foi possivel iniciar o processo dotnet.");
                }
                item.ProcessId = process.Id;
                WriteLine($"Processo PID {process.Id} iniciado.", true);

                async Task ReadOutputAsync(StreamReader reader, string prefix)
                {
                    while (await reader.ReadLineAsync(token).ConfigureAwait(false) is { } line)
                    {
                        Interlocked.Exchange(ref lastOutputTicks, stopwatch.Elapsed.Ticks);
                        item.LastOutputAt = DateTimeOffset.Now;
                        item.NoOutputWarning = false;
                        WriteLine(prefix + line);
                    }
                }

                pending = [process.WaitForExitAsync(token), ReadOutputAsync(process.StandardOutput, ""), ReadOutputAsync(process.StandardError, "ERR: ")];
                var completion = Task.WhenAll(pending);
                while (!completion.IsCompleted)
                {
                    await Task.WhenAny(completion, Task.Delay(options.HeartbeatInterval, token)).ConfigureAwait(false);
                    token.ThrowIfCancellationRequested();
                    foreach (var task in pending.Where(task => task.IsFaulted))
                    {
                        await task.ConfigureAwait(false);
                    }
                    if (completion.IsCompleted)
                    {
                        break;
                    }
                    var silence = stopwatch.Elapsed - TimeSpan.FromTicks(Interlocked.Read(ref lastOutputTicks));
                    item.NoOutputWarning = silence >= options.NoOutputWarningAfter;
                    item.LastHeartbeatAt = DateTimeOffset.Now;
                    WriteLine($"ACOMPANHAMENTO: PID {process.Id}, decorrido {stopwatch.Elapsed:hh\\:mm\\:ss}, sem saida ha {silence:hh\\:mm\\:ss}."
                        + (item.NoOutputWarning ? " AVISO: sem novas mensagens; isso nao confirma travamento." : ""), true);
                }
                await completion.ConfigureAwait(false);
                exitCode = process.ExitCode;
            }
            catch (Exception executionError)
            {
                timedOut = executionError is OperationCanceledException && !cancellationToken.IsCancellationRequested;
                cancelled = executionError is OperationCanceledException && cancellationToken.IsCancellationRequested;
                runCancellation.Cancel();
                try
                {
                    if (started && !process.HasExited)
                    {
                        process.Kill(entireProcessTree: true);
                        await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
                    }
                }
                catch (Exception cleanupError)
                {
                    cleanupFailed = true;
                    throw new IOException($"Nao foi possivel encerrar o processo PID {item.ProcessId}. {cleanupError.Message}", executionError);
                }
                finally
                {
                    try
                    {
                        await Task.WhenAll(pending).WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
                    }
                    catch
                    {
                        // Cancellation or the original read error has already been recorded.
                    }
                }
                throw;
            }

            if (exitCode == 0 && item.Kind == ReleaseKind.MauiAndroid)
            {
                ReportAndroidOutput(item.OutputDirectory, writeSummaryLog);
            }
            if (exitCode == 0 && item.Kind == ReleaseKind.PrintServer)
            {
                CopyPrinterServiceScript(projectFile, item.OutputDirectory, text => WriteLine(text));
            }
            if (exitCode != 0)
            {
                error = $"dotnet publish terminou com codigo {exitCode}.";
            }
            WriteLine($"Finalizado: exit code {exitCode}; duracao {stopwatch.Elapsed.TotalSeconds:F1} s.", true);
        }
        catch (Exception exception)
        {
            cancelled |= exception is OperationCanceledException && cancellationToken.IsCancellationRequested;
            error = cleanupFailed ? exception.Message
                : timedOut ? $"Limite de {options.TimeoutFor(item.Kind).TotalMinutes:F0} min excedido; processo encerrado."
                : cancelled ? "Execucao cancelada pelo usuario."
                : exception.Message;
            exitCode = timedOut ? -2 : cancelled ? -3 : -1;
            var line = $"[{DateTime.Now:HH:mm:ss}] ERRO: {error}";
            writeItemLog(line);
            try
            {
                await File.AppendAllTextAsync(logFile, line + Environment.NewLine, new UTF8Encoding(false)).ConfigureAwait(false);
            }
            catch (Exception logError)
            {
                error += $" Nao foi possivel gravar o log: {logError.Message}";
            }
        }

        stopwatch.Stop();
        item.ExitCode = exitCode;
        item.FinishedAt = item.LastHeartbeatAt = DateTimeOffset.Now;
        item.Message = error;
        item.Status = timedOut ? "Tempo esgotado" : cancelled ? "Cancelado" : exitCode == 0 ? "Concluido" : "Falhou";
        writeSummaryLog($"{item.DisplayName}: {item.Status} ({stopwatch.Elapsed.TotalSeconds:F1} s). {error}");
        return new ReleaseRunResult
        {
            Item = item,
            LogFile = logFile,
            CommandText = commandText,
            ExitCode = exitCode,
            Succeeded = exitCode == 0,
            Duration = stopwatch.Elapsed,
            TimedOut = timedOut,
            Cancelled = cancelled,
            ErrorMessage = error,
            ProcessCleanupFailed = cleanupFailed
        };
    }
}
