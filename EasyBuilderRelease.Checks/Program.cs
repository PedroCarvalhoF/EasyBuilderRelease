using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using EasyBuilderRelease;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.FirstOrDefault() == "--child")
        {
            File.WriteAllText(args[1], Environment.ProcessId.ToString());
            Thread.Sleep(Timeout.Infinite);
            return 0;
        }
        if (args.FirstOrDefault() == "publish")
        {
            var output = args[Array.IndexOf(args, "-o") + 1];
            Directory.CreateDirectory(output);
            var projectName = Path.GetFileNameWithoutExtension(args[1]);
            if (projectName == "Hang")
            {
                var childInfo = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true };
                childInfo.ArgumentList.Add("--child");
                childInfo.ArgumentList.Add(Path.Combine(output, "child.pid"));
                using var child = Process.Start(childInfo);
                Console.WriteLine("publicador aguardando indefinidamente");
                Thread.Sleep(Timeout.Infinite);
            }
            if (projectName == "Slow")
            {
                Console.WriteLine("publicador em etapa silenciosa");
                Thread.Sleep(1200);
            }
            File.WriteAllText(Path.Combine(output, "app-Signed.apk"), "signed");
            File.WriteAllText(Path.Combine(output, "app.apk"), "unsigned");
            for (var index = 0; index < 2500; index++)
            {
                Console.WriteLine($"stdout-{index}");
            }
            Console.Error.WriteLine("stderr-final");
            return Path.GetFileName(args[1]) == "Failure.csproj" ? 3 : 0;
        }

        var artifacts = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../artifacts", Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(artifacts);
        try
        {
            CheckLayout(artifacts);
            CheckSettings(artifacts);
            CheckLogDisplay();
            Task.Run(() => CheckRunnerAsync(artifacts)).GetAwaiter().GetResult();
            CheckQueue(artifacts, parallel: false);
            CheckQueue(artifacts, parallel: true);
            SaveLayoutPreview(artifacts);
            Console.WriteLine($"PASS: preservacao, logs, timeout, processo filho, cancelamento, MAUI lento, acompanhamento e continuidade da fila. Evidencias: {artifacts}");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            return 1;
        }
    }

    private static void CheckLayout(string artifacts)
    {
        var legacy = Path.Combine(artifacts, "COMERCIO_FACIL_RELEASE_ANTIGO", "subpasta");
        Directory.CreateDirectory(legacy);
        var sentinel = Path.Combine(legacy, "preservar.txt");
        File.WriteAllText(sentinel, "original");
        var root = ReleaseLayout.CreateRoot(artifacts);
        var emptyFolder = Path.Combine(root, "pasta-vazia");
        Directory.CreateDirectory(emptyFolder);
        Assert(root == Path.Combine(artifacts, "COMERCIO_FACIL_RELEASE"), "Nome da pasta fixa");
        Assert(ReleaseLayout.CreateRoot(artifacts) == root, "Reutilizar pasta fixa");
        Assert(File.ReadAllText(sentinel) == "original" && Directory.Exists(emptyFolder), "Preservar pastas existentes");
        foreach (var kind in Enum.GetValues<ReleaseKind>())
        {
            var expected = kind switch
            {
                ReleaseKind.MauiAndroid => Path.Combine("MeuProjeto", "Android"),
                ReleaseKind.MauiWindows => Path.Combine("MeuProjeto", "Windows"),
                _ => "MeuProjeto"
            };
            Assert(new ReleaseItem(kind, "MeuProjeto.csproj").OutputDirectory == expected, $"Pasta por projeto: {kind}");
        }
        Assert(ReleaseLayout.CreateRunLogsDirectory(root) != ReleaseLayout.CreateRunLogsDirectory(root), "Logs exclusivos por execucao");
    }

    private static void CheckLogDisplay()
    {
        using var form = new Form1();
        using var box = new TextBox { Multiline = true };
        var append = typeof(Form1).GetMethod("AppendLog", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var flush = typeof(Form1).GetMethod("FlushPendingLogs", BindingFlags.NonPublic | BindingFlags.Instance)!;
        Parallel.For(0, 3000, index => append.Invoke(form, [box, $"linha-{index:D4}-" + new string('x', 100)]));
        Assert(box.TextLength == 0, "Atualizar tela em lotes");
        flush.Invoke(form, null);
        Assert(box.TextLength <= 120_000 && box.TextLength > 0, "Limitar memoria do log visivel");
        append.Invoke(form, [box, "ultima-linha"]);
        flush.Invoke(form, null);
        Assert(box.Text.EndsWith("ultima-linha" + Environment.NewLine), "Preservar linhas mais recentes");
    }

    private static void CheckSettings(string artifacts)
    {
        var store = new LastReleaseStore(Path.Combine(artifacts, "settings"));
        store.Save(new LastReleaseSettings { MauiTimeoutMinutes = 360, OtherTimeoutMinutes = 90 });
        Assert(store.Load().MauiTimeoutMinutes == 360 && store.Load().OtherTimeoutMinutes == 90, "Persistir limites escolhidos");
        File.WriteAllText(store.SettingsFile, "{\"Projects\":[]}");
        Assert(store.Load().MauiTimeoutMinutes == 180 && store.Load().OtherTimeoutMinutes == 60, "Configuracao anterior recebe limites padrao");
    }

    private static async Task CheckRunnerAsync(string artifacts)
    {
        var fakeSdk = Path.Combine(artifacts, "fake-sdk");
        Directory.CreateDirectory(fakeSdk);
        foreach (var file in Directory.EnumerateFiles(AppContext.BaseDirectory))
        {
            File.Copy(file, Path.Combine(fakeSdk, Path.GetFileName(file)));
        }
        File.Copy(Path.Combine(AppContext.BaseDirectory, "EasyBuilderRelease.Checks.exe"), Path.Combine(fakeSdk, "dotnet.exe"));
        var originalPath = Environment.GetEnvironmentVariable("PATH");
        Environment.SetEnvironmentVariable("PATH", fakeSdk + Path.PathSeparator + originalPath);
        try
        {
            var root = ReleaseLayout.CreateRoot(artifacts);
            var item = new ReleaseItem(ReleaseKind.MauiAndroid, Path.Combine(artifacts, "App.csproj"))
            {
                OutputDirectory = Path.Combine(root, "App", "Android")
            };
            var preserved = Path.Combine(item.OutputDirectory, "auxiliar", "preservar.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(preserved)!);
            File.WriteAllText(preserved, "preservado");
            var emptyFolder = Path.Combine(item.OutputDirectory, "vazia");
            Directory.CreateDirectory(emptyFolder);
            var runner = new ReleaseRunner();
            var lines = new ConcurrentQueue<string>();
            var first = await runner.RunAsync(item, ReleaseLayout.CreateRunLogsDirectory(root), lines.Enqueue, lines.Enqueue);
            var firstLog = File.ReadAllText(first.LogFile);
            Assert(first.Succeeded && first.Duration > TimeSpan.Zero, "Publicacao e duracao");
            Assert(firstLog.Contains("stdout-2499") && firstLog.Contains("ERR: stderr-final"), "Gravar stdout e stderr completos");
            Assert(Directory.Exists(emptyFolder) && File.ReadAllText(preserved) == "preservado", "Preservar saida Android");
            Assert(File.Exists(Path.Combine(item.OutputDirectory, "app.apk")), "Preservar APK auxiliar");
            var second = await runner.RunAsync(item, ReleaseLayout.CreateRunLogsDirectory(root), lines.Enqueue, lines.Enqueue);
            Assert(second.Succeeded && first.LogFile != second.LogFile && File.ReadAllText(first.LogFile) == firstLog, "Repetir sem sobrescrever logs anteriores");
            item.ProjectFile = Path.Combine(artifacts, "Failure.csproj");
            var failed = await runner.RunAsync(item, ReleaseLayout.CreateRunLogsDirectory(root), lines.Enqueue, lines.Enqueue);
            Assert(!failed.Succeeded && failed.ExitCode == 3 && File.ReadAllText(preserved) == "preservado", "Falha preserva saidas");
            var service = new ReleaseItem(ReleaseKind.PrintServer, Path.Combine(artifacts, "Printer.csproj"))
            {
                OutputDirectory = Path.Combine(root, "Printer")
            };
            File.WriteAllText(Path.Combine(artifacts, "servico-impressao.bat"), "echo servico");
            var printed = await runner.RunAsync(service, ReleaseLayout.CreateRunLogsDirectory(root), lines.Enqueue, lines.Enqueue);
            Assert(printed.Succeeded && File.ReadAllText(Path.Combine(service.OutputDirectory, "servico-impressao.bat")) == "echo servico", "Copiar script de impressao");
            await CheckMonitoringAsync(artifacts, runner, lines);
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", originalPath);
        }
    }

    private static async Task CheckMonitoringAsync(string artifacts, ReleaseRunner runner, ConcurrentQueue<string> lines)
    {
        var root = ReleaseLayout.CreateRoot(artifacts);
        var options = new ReleaseRunOptions
        {
            MauiTimeout = TimeSpan.FromSeconds(5),
            OtherTimeout = TimeSpan.FromMilliseconds(500),
            HeartbeatInterval = TimeSpan.FromMilliseconds(100),
            NoOutputWarningAfter = TimeSpan.FromMilliseconds(200)
        };
        Assert(new ReleaseRunOptions().TimeoutFor(ReleaseKind.MauiAndroid) == TimeSpan.FromHours(3), "Limite MAUI separado");
        var slow = new ReleaseItem(ReleaseKind.MauiAndroid, Path.Combine(artifacts, "Slow.csproj")) { OutputDirectory = Path.Combine(root, "Slow", "Android") };
        var slowResult = await runner.RunAsync(slow, ReleaseLayout.CreateRunLogsDirectory(root), lines.Enqueue, lines.Enqueue, options: options);
        Assert(slowResult.Succeeded && slowResult.Duration > options.OtherTimeout, "MAUI lento pode superar o limite dos demais");
        var slowLog = File.ReadAllText(slowResult.LogFile);
        Assert(slowLog.Contains("ACOMPANHAMENTO") && slowLog.Contains("nao confirma travamento"), "Silencio gera aviso, sem falso timeout");

        var hang = new ReleaseItem(ReleaseKind.Api, Path.Combine(artifacts, "Hang.csproj")) { OutputDirectory = Path.Combine(root, "Hang") };
        var logs = ReleaseLayout.CreateRunLogsDirectory(root);
        var hangOptions = new ReleaseRunOptions { OtherTimeout = TimeSpan.FromSeconds(3), HeartbeatInterval = TimeSpan.FromMilliseconds(100), NoOutputWarningAfter = TimeSpan.FromMilliseconds(200) };
        var monitor = new ReleaseRunMonitor(root, logs, [hang], hangOptions, false);
        var hangTask = runner.RunAsync(hang, logs, lines.Enqueue, lines.Enqueue, options: hangOptions);
        await Task.Delay(900);
        monitor.Save();
        var firstState = ReleaseRunMonitor.LoadLatest(root)!;
        Assert(firstState.Status == "Executando" && firstState.Items[0].ProcessId > 0 && firstState.Items[0].LastHeartbeatAt is not null, "Persistir acompanhamento durante a execucao");
        var lastOutput = hang.LastOutputAt;
        await Task.Delay(400);
        monitor.Save();
        Assert(ReleaseRunMonitor.LoadLatest(root)!.UpdatedAt > firstState.UpdatedAt && hang.LastOutputAt == lastOutput, "Heartbeat nao simula nova saida do build");
        var timedOut = await hangTask.WaitAsync(TimeSpan.FromSeconds(15));
        Assert(timedOut.TimedOut && !timedOut.Succeeded && hang.Status == "Tempo esgotado", "Timeout com resultado distinto");
        await AssertProcessStoppedAsync(hang.ProcessId!.Value);
        var childFile = Path.Combine(hang.OutputDirectory, "child.pid");
        Assert(File.Exists(childFile), "Publicador simulado iniciou processo filho");
        await AssertProcessStoppedAsync(int.Parse(File.ReadAllText(childFile)));
        monitor.Finish("Concluido com falhas");
        monitor.Save();
        var final = ReleaseRunMonitor.LoadLatest(root)!;
        Assert(final.FinishedAt is not null && final.Items[0].ExitCode == -2, "Resultado final persistido");

        var cancelledItem = new ReleaseItem(ReleaseKind.Api, Path.Combine(artifacts, "Hang.csproj")) { OutputDirectory = Path.Combine(root, "Cancelled") };
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        var cancelled = await runner.RunAsync(cancelledItem, ReleaseLayout.CreateRunLogsDirectory(root), lines.Enqueue, lines.Enqueue, cancellation.Token);
        Assert(cancelled.Cancelled && !cancelled.TimedOut && cancelled.ExitCode == -3, "Cancelamento distinto de timeout");
        await AssertProcessStoppedAsync(cancelledItem.ProcessId!.Value);
        await AssertProcessStoppedAsync(int.Parse(File.ReadAllText(Path.Combine(cancelledItem.OutputDirectory, "child.pid"))));

        var badLogs = Path.Combine(artifacts, "arquivo-no-lugar-de-pasta");
        File.WriteAllText(badLogs, "preservar");
        var logFailure = await runner.RunAsync(slow, badLogs, lines.Enqueue, lines.Enqueue);
        Assert(!logFailure.Succeeded && logFailure.ErrorMessage!.Contains("log"), "Falha de arquivo tratada sem escapar do runner");
        Assert(File.ReadAllText(Path.Combine(logs, ReleaseRunMonitor.FileName)) == System.Text.Json.JsonSerializer.Serialize(final, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }), "Historico da execucao preservado");
    }

    private static async Task AssertProcessStoppedAsync(int processId)
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            try
            {
                using var process = Process.GetProcessById(processId);
                if (process.HasExited) return;
            }
            catch (ArgumentException)
            {
                return;
            }
            await Task.Delay(100);
        }
        throw new InvalidOperationException($"Processo {processId} permaneceu ativo apos encerramento.");
    }

    private static void CheckQueue(string artifacts, bool parallel)
    {
        var originalPath = Environment.GetEnvironmentVariable("PATH");
        Environment.SetEnvironmentVariable("PATH", Path.Combine(artifacts, "fake-sdk") + Path.PathSeparator + originalPath);
        try
        {
            foreach (var apiProject in new[] { "Failure", "Hang", "Cancel" })
            {
                using var form = new Form1();
                _ = form.Handle;
                using var cancellation = new CancellationTokenSource();
                var items = (List<ReleaseItem>)typeof(Form1).GetField("_releaseItems", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(form)!;
                var root = Path.Combine(artifacts, (parallel ? "parallel-" : "queue-") + apiProject);
                foreach (var (kind, name) in new[] { (ReleaseKind.Api, apiProject == "Cancel" ? "Hang" : apiProject), (ReleaseKind.WindowsForms, "Desktop"), (ReleaseKind.BlazorWeb, "Blazor") })
                {
                    var fileName = parallel && apiProject == "Cancel" && kind == ReleaseKind.WindowsForms ? "Hang" : name;
                    items.Add(new ReleaseItem(kind, Path.Combine(artifacts, fileName + ".csproj")) { OutputDirectory = Path.Combine(root, name) });
                }
                typeof(Form1).GetField("_releaseCancellation", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(form, cancellation);
                typeof(Form1).GetField("_runOptions", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(form, new ReleaseRunOptions { OtherTimeout = TimeSpan.FromSeconds(3), HeartbeatInterval = TimeSpan.FromMilliseconds(100) });
                if (apiProject == "Cancel") cancellation.CancelAfter(TimeSpan.FromSeconds(2));
                var methodName = parallel ? "RunReleaseItemsInParallelAsync" : "RunReleaseItemsInQueueAsync";
                var task = (Task<IReadOnlyCollection<ReleaseRunResult>>)typeof(Form1).GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(form, [Path.Combine(root, "logs")])!;
                var limit = Stopwatch.StartNew();
                while (!task.IsCompleted && limit.Elapsed < TimeSpan.FromSeconds(20))
                {
                    Application.DoEvents();
                    Thread.Sleep(10);
                }
                Assert(task.IsCompleted, "Fila deve terminar mesmo com falha ou timeout");
                var results = task.GetAwaiter().GetResult().ToList();
                if (apiProject == "Cancel")
                {
                    Assert(results.All(result => result.Cancelled), "Cancelar encerra ativos e cancela pendentes");
                    if (!parallel) Assert(!Directory.Exists(Path.Combine(root, "Desktop")), "Cancelar impede iniciar os proximos projetos");
                }
                else
                {
                    Assert(!results[0].Succeeded && results[1].Succeeded && results[2].Item.Status == "Bloqueado", "Fila continua e Blazor fica bloqueado apos falha da API");
                }
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", originalPath);
        }
    }

    private static void SaveLayoutPreview(string artifacts)
    {
        using var form = new Form1 { ClientSize = new Size(1280, 980) };
        var loadHandler = typeof(Form1).GetMethod("Form1_Load", BindingFlags.NonPublic | BindingFlags.Instance)!.CreateDelegate<EventHandler>(form);
        form.Load -= loadHandler;
        form.ShowInTaskbar = false;
        form.StartPosition = FormStartPosition.Manual;
        form.Location = new Point(-30000, -30000);
        form.Show();
        Application.DoEvents();
        using var bitmap = new Bitmap(form.Width, form.Height);
        form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size));
        bitmap.Save(Path.Combine(artifacts, "monitor-layout.png"));
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
