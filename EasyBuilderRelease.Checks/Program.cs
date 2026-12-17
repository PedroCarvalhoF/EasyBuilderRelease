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
            CheckFixedReleaseList(artifacts);
            CheckLogDisplay();
            Task.Run(() => CheckRunnerAsync(artifacts)).GetAwaiter().GetResult();
            CheckQueue(artifacts);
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
        var box = (TextBox)typeof(Form1).GetField("releaseLog", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(form)!;
        var append = typeof(Form1).GetMethod("AppendLog", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var flush = typeof(Form1).GetMethod("FlushPendingLogs", BindingFlags.NonPublic | BindingFlags.Instance)!;
        Parallel.For(0, 3000, index => append.Invoke(form, [$"linha-{index:D4}-" + new string('x', 100)]));
        Assert(box.TextLength == 0, "Atualizar tela em lotes");
        flush.Invoke(form, null);
        Assert(box.TextLength <= 120_000 && box.TextLength > 100_000, "Limitar memoria do log visivel");
        append.Invoke(form, ["ultima-linha"]);
        flush.Invoke(form, null);
        Assert(box.Text.EndsWith("ultima-linha" + Environment.NewLine), "Preservar linhas mais recentes");
    }

    private static void CheckSettings(string artifacts)
    {
        var store = new LastReleaseStore(Path.Combine(artifacts, "settings"));
        store.Save(new LastReleaseSettings { OtherTimeoutMinutes = 90, RemovedReleaseKinds = ["BeeonManagerBlazor"] });
        Assert(store.Load().OtherTimeoutMinutes == 90 && store.Load().RemovedReleaseKinds.SequenceEqual(["BeeonManagerBlazor"]), "Persistir limite e itens removidos");
        File.WriteAllText(store.SettingsFile, """{"Projects":[{"Kind":"MauiAndroid","ProjectFile":"App.csproj"}]}""");
        Assert(store.Load().OtherTimeoutMinutes == 60 && store.Load().RemovedReleaseKinds.Count == 0, "Configuracao anterior recebe lista e limite padrao");
    }

    private static void CheckFixedReleaseList(string artifacts)
    {
        using var form = new Form1();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = typeof(Form1);
        var store = new LastReleaseStore(Path.Combine(artifacts, "queue-settings"));
        type.GetField("_lastReleaseStore", flags)!.SetValue(form, store);
        var load = type.GetMethod("LoadReleaseList", flags)!;
        var rows = (ListView)type.GetField("releaseList", flags)!.GetValue(form)!;
        _ = rows.Handle;
        var expected = new[]
        {
            "EasyLoginBase", "EasyLoginBase.WebAppBlazor2", "EasyManager.BeeonManagerBlazor", "EasyManagerServidorImpressoras",
            "EasyManager.BeeonManagerBlazor.Release", "EasyIAGestor", "EasyManager.BeeonManagerBlazor.Monitoramento",
            "EasyManager.Integrations.Asaas.Api", "EasyManager.Integrations.InfinitePay.Api", "EasyManager.Integrations.MercadoPago.Api",
            "EasyManagerApp (Android)", "EasyManagerApp (Windows)"
        };
        string[] VisibleNames() => rows.Items.Cast<ListViewItem>().Select(row => row.Text).ToArray();

        load.Invoke(form, [null]);
        Assert(VisibleNames().SequenceEqual(expected), "Fila fixa na ordem solicitada");
        Assert(((ReleaseItem)rows.Items[3].Tag!).ProjectFile.EndsWith("EasyManagerServidorImpressoras.slnx"), "Fila usa a solucao do servidor");
        Assert(((ReleaseItem)rows.Items[5].Tag!).ProjectFile.EndsWith("EasyIAGestor.slnx"), "Fila usa a solucao do EasyIAGestor");
        var android = (ReleaseItem)rows.Items[^2].Tag!;
        var windows = (ReleaseItem)rows.Items[^1].Tag!;
        Assert(android.ProjectFile == windows.ProjectFile && android.OutputDirectory == Path.Combine("EasyManagerApp", "Android")
            && windows.OutputDirectory == Path.Combine("EasyManagerApp", "Windows"), "MAUI compartilha o projeto e separa as saidas por plataforma");
        rows.Items[^1].Selected = true;
        type.GetMethod("RemoveSelectedItem", flags)!.Invoke(form, null);
        Assert(VisibleNames().SequenceEqual(expected.SkipLast(1)), "Remover somente a plataforma selecionada");
        rows.Items.Cast<ListViewItem>().Single(row => row.Text == "EasyManager.Integrations.InfinitePay.Api").Selected = true;
        type.GetMethod("RemoveSelectedItem", flags)!.Invoke(form, null);
        load.Invoke(form, [store.Load().RemovedReleaseKinds]);
        Assert(VisibleNames().SequenceEqual(expected.SkipLast(1).Where(name => name != "EasyManager.Integrations.InfinitePay.Api")),
            "Reabrir sem os itens removidos e manter as outras integracoes");
        type.GetMethod("RestoreReleaseList", flags)!.Invoke(form, null);
        Assert(VisibleNames().SequenceEqual(expected) && store.Load().RemovedReleaseKinds.Count == 0, "Restaurar a fila completa na ordem original");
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
            var item = new ReleaseItem(ReleaseKind.MauiAndroid, WriteProject(artifacts, "App", ReleaseKind.MauiAndroid))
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
            item.ProjectFile = WriteProject(artifacts, "Failure", ReleaseKind.MauiAndroid);
            var failed = await runner.RunAsync(item, ReleaseLayout.CreateRunLogsDirectory(root), lines.Enqueue, lines.Enqueue);
            Assert(!failed.Succeeded && failed.ExitCode == 3 && File.ReadAllText(preserved) == "preservado", "Falha preserva saidas");
            var solution = Path.Combine(artifacts, "Printer.slnx");
            var printerDirectory = Path.Combine(artifacts, "Print Server");
            var project = WriteProject(printerDirectory, "Printer", ReleaseKind.PrintServer);
            File.WriteAllText(solution, """<Solution><Project Path="Print Server/Printer.csproj" /><Project Path="Utility/Utility.csproj" /></Solution>""");
            var service = new ReleaseItem(ReleaseKind.PrintServer, solution)
            {
                OutputDirectory = Path.Combine(root, "Printer")
            };
            File.WriteAllText(Path.Combine(printerDirectory, "servico-impressao.bat"), "echo servico");
            var printed = await runner.RunAsync(service, ReleaseLayout.CreateRunLogsDirectory(root), lines.Enqueue, lines.Enqueue);
            Assert(printed.Succeeded && printed.CommandText.Contains($"\"{project}\"") && printed.CommandText.Contains("--runtime win-x64 --self-contained true"), "Publicar o projeto principal da solucao de impressao para win-x64");
            Assert(File.ReadAllText(Path.Combine(service.OutputDirectory, "servico-impressao.bat")) == "echo servico", "Copiar script de impressao");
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
        var slow = new ReleaseItem(ReleaseKind.MauiAndroid, WriteProject(artifacts, "Slow", ReleaseKind.MauiAndroid)) { OutputDirectory = Path.Combine(root, "Slow", "Android") };
        var slowResult = await runner.RunAsync(slow, ReleaseLayout.CreateRunLogsDirectory(root), lines.Enqueue, lines.Enqueue, options: options);
        Assert(slowResult.Succeeded && slowResult.Duration > options.OtherTimeout, "MAUI lento pode superar o limite dos demais");
        var slowLog = File.ReadAllText(slowResult.LogFile);
        Assert(slowLog.Contains("ACOMPANHAMENTO") && slowLog.Contains("nao confirma travamento"), "Silencio gera aviso, sem falso timeout");

        var hang = new ReleaseItem(ReleaseKind.Api, WriteProject(artifacts, "Hang", ReleaseKind.Api)) { OutputDirectory = Path.Combine(root, "Hang") };
        var logs = ReleaseLayout.CreateRunLogsDirectory(root);
        var hangOptions = new ReleaseRunOptions { OtherTimeout = TimeSpan.FromSeconds(10), HeartbeatInterval = TimeSpan.FromMilliseconds(100), NoOutputWarningAfter = TimeSpan.FromMilliseconds(200) };
        var monitor = new ReleaseRunMonitor(root, logs, [hang], hangOptions);
        var hangTask = runner.RunAsync(hang, logs, lines.Enqueue, lines.Enqueue, options: hangOptions);
        var hangChildId = await WaitForChildPidAsync(hang.OutputDirectory);
        await Task.Delay(200);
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
        await AssertProcessStoppedAsync(hangChildId);
        monitor.Finish("Concluido com falhas");
        monitor.Save();
        var final = ReleaseRunMonitor.LoadLatest(root)!;
        Assert(final.FinishedAt is not null && final.Items[0].ExitCode == -2, "Resultado final persistido");

        var cancelledItem = new ReleaseItem(ReleaseKind.Api, Path.Combine(artifacts, "Hang.csproj")) { OutputDirectory = Path.Combine(root, "Cancelled") };
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var cancelledTask = runner.RunAsync(cancelledItem, ReleaseLayout.CreateRunLogsDirectory(root), lines.Enqueue, lines.Enqueue, cancellation.Token);
        var cancelledChildId = await WaitForChildPidAsync(cancelledItem.OutputDirectory);
        cancellation.Cancel();
        var cancelled = await cancelledTask;
        Assert(cancelled.Cancelled && !cancelled.TimedOut && cancelled.ExitCode == -3, "Cancelamento distinto de timeout");
        await AssertProcessStoppedAsync(cancelledItem.ProcessId!.Value);
        await AssertProcessStoppedAsync(cancelledChildId);

        var badLogs = Path.Combine(artifacts, "arquivo-no-lugar-de-pasta");
        File.WriteAllText(badLogs, "preservar");
        var logFailure = await runner.RunAsync(slow, badLogs, lines.Enqueue, lines.Enqueue);
        Assert(!logFailure.Succeeded && logFailure.ErrorMessage!.Contains("log"), "Falha de arquivo tratada sem escapar do runner");
        Assert(File.ReadAllText(Path.Combine(logs, ReleaseRunMonitor.FileName)) == System.Text.Json.JsonSerializer.Serialize(final, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }), "Historico da execucao preservado");
    }

    private static async Task<int> WaitForChildPidAsync(string outputDirectory)
    {
        var path = Path.Combine(outputDirectory, "child.pid");
        var elapsed = Stopwatch.StartNew();
        while (elapsed.Elapsed < TimeSpan.FromSeconds(9))
        {
            if (File.Exists(path) && int.TryParse(File.ReadAllText(path), out var processId))
            {
                return processId;
            }

            await Task.Delay(100);
        }

        throw new InvalidOperationException("O publicador simulado não iniciou o processo filho a tempo.");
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

    private static void CheckQueue(string artifacts)
    {
        var originalPath = Environment.GetEnvironmentVariable("PATH");
        Environment.SetEnvironmentVariable("PATH", Path.Combine(artifacts, "fake-sdk") + Path.PathSeparator + originalPath);
        try
        {
            foreach (var apiProject in new[] { "Api", "Failure", "Hang", "Cancel", "Removed" })
            {
                using var form = new Form1();
                _ = form.Handle;
                using var cancellation = new CancellationTokenSource();
                var items = (List<ReleaseItem>)typeof(Form1).GetField("_releaseItems", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(form)!;
                var root = Path.Combine(artifacts, "queue-" + apiProject);
                var projects = new (ReleaseKind Kind, string Name)[]
                {
                    (ReleaseKind.Api, apiProject == "Cancel" ? "Hang" : apiProject),
                    (ReleaseKind.BlazorWeb, "Blazor"),
                    (ReleaseKind.BeeonManagerBlazor, "Beeon"),
                    (ReleaseKind.PrintServer, "Server"),
                    (ReleaseKind.BeeonManagerBlazorRelease, "Beeon.Release"),
                    (ReleaseKind.EasyIAGestor, "EasyIAGestor"),
                    (ReleaseKind.BeeonManagerBlazorMonitoramento, "EasyManager.BeeonManagerBlazor.Monitoramento"),
                    (ReleaseKind.AsaasApi, "EasyManager.Integrations.Asaas.Api"),
                    (ReleaseKind.InfinitePayApi, "EasyManager.Integrations.InfinitePay.Api"),
                    (ReleaseKind.MercadoPagoApi, "EasyManager.Integrations.MercadoPago.Api"),
                    (ReleaseKind.MauiAndroid, "EasyManagerApp"),
                    (ReleaseKind.MauiWindows, "EasyManagerApp")
                };
                foreach (var (kind, name) in projects)
                {
                    if (apiProject == "Removed" && kind == ReleaseKind.Api) continue;
                    var projectFile = WriteProject(root, name, kind);
                    if (kind == ReleaseKind.EasyIAGestor)
                    {
                        projectFile = Path.ChangeExtension(projectFile, ".slnx");
                        File.WriteAllText(projectFile, """<Solution><Project Path="EasyIAGestor.csproj" /></Solution>""");
                    }

                    var item = new ReleaseItem(kind, projectFile);
                    item.OutputDirectory = Path.Combine(root, "output", item.OutputDirectory);
                    items.Add(item);
                }
                typeof(Form1).GetField("_releaseCancellation", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(form, cancellation);
                var options = new ReleaseRunOptions
                {
                    OtherTimeout = TimeSpan.FromSeconds(15),
                    HeartbeatInterval = TimeSpan.FromMilliseconds(100)
                };
                typeof(Form1).GetField("_runOptions", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(form, options);
                if (apiProject == "Cancel") cancellation.CancelAfter(TimeSpan.FromSeconds(2));
                var task = (Task<IReadOnlyCollection<ReleaseRunResult>>)typeof(Form1).GetMethod("RunReleaseItemsInQueueAsync", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(form, [Path.Combine(root, "logs")])!;
                var limit = Stopwatch.StartNew();
                while (!task.IsCompleted && limit.Elapsed < TimeSpan.FromSeconds(90))
                {
                    Application.DoEvents();
                    Thread.Sleep(10);
                }
                Assert(task.IsCompleted, "Fila deve terminar mesmo com falha ou timeout");
                var results = task.GetAwaiter().GetResult().ToList();
                Assert(results.Select(result => result.Item).SequenceEqual(items), "Manter a ordem da lista nos resultados");
                if (apiProject == "Cancel")
                {
                    Assert(results.All(result => result.Cancelled), "Cancelar encerra ativos e cancela pendentes");
                    Assert(items.Skip(1).All(item => item.StartedAt is null), "Cancelar impede iniciar os proximos projetos");
                }
                else if (apiProject is "Api" or "Removed")
                {
                    var failures = results.Where(result => !result.Succeeded)
                        .Select(result => $"{result.Item.DisplayName} ({result.ErrorMessage})").ToArray();
                    Assert(failures.Length == 0, $"A fila publica todos os itens habilitados. Falhas: {string.Join(", ", failures)}");
                    Assert(results.Select(result => result.LogFile).Distinct().Count() == results.Count, "Cada item preserva seu log completo");
                    Assert(items.Zip(items.Skip(1)).All(pair => pair.First.FinishedAt <= pair.Second.StartedAt), "Cada publicacao termina antes da proxima");
                    var easyIAGestor = results.Single(result => result.Item.Kind == ReleaseKind.EasyIAGestor);
                    Assert(easyIAGestor.CommandText.Contains("EasyIAGestor.csproj") && easyIAGestor.CommandText.Contains("-f net10.0-windows --runtime win-x64 --self-contained true"), "EasyIAGestor publica o projeto WinForms da solucao");
                    Assert(results.Where(result => result.Item.Kind is ReleaseKind.Api or ReleaseKind.BeeonManagerBlazor)
                        .All(result => result.CommandText.Contains("-f net10.0 -o")), "API principal e BeeOn Manager publicam com .NET 10");
                    Assert(results[^6].CommandText.Contains("EasyManager.BeeonManagerBlazor.Monitoramento.csproj")
                        && results[^6].CommandText.Contains("-f net9.0 -o"), "Monitoramento publica com .NET 9");
                    Assert(results.SkipLast(2).TakeLast(3).All(result => result.CommandText.Contains(result.Item.Name + ".csproj")
                        && result.CommandText.Contains("-f net10.0 -o")), "As tres APIs de integracao publicam com .NET 10");
                    Assert(results[^2].CommandText.Contains("-f net10.0-android -p:AndroidPackageFormat=apk") && results[^1].CommandText.Contains("-f net10.0-windows10.0.19041.0 -p:WindowsPackageType=None -p:RuntimeIdentifierOverride=win10-x64"), "Publicar MAUI com .NET 10 e as opcoes de cada plataforma");
                }
                else
                {
                    Assert(!results[0].Succeeded && results[1].Item.Status == "Bloqueado" && results[2].Item.Status == "Bloqueado"
                        && results[4].Item.Status == "Bloqueado" && results[6].Item.Status == "Bloqueado"
                        && results[3].Succeeded && results[5].Succeeded && results.Skip(7).All(result => result.Succeeded),
                        "As publicacoes independentes seguem se a API falhar e bloquear os Blazor");
                }
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", originalPath);
        }
    }

    private static string WriteProject(string directory, string name, ReleaseKind kind)
    {
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, name + ".csproj");
        var isMaui = kind is ReleaseKind.MauiAndroid or ReleaseKind.MauiWindows;
        var isWindowsForms = kind is ReleaseKind.WindowsForms or ReleaseKind.EasyIAGestor;
        var sdk = isWindowsForms || isMaui ? "Microsoft.NET.Sdk" : "Microsoft.NET.Sdk.Web";
        var targets = isMaui
            ? $"<TargetFrameworks>{ReleaseKind.MauiAndroid.TargetFramework()};{ReleaseKind.MauiWindows.TargetFramework()}</TargetFrameworks>"
            : $"<TargetFramework>{kind.TargetFramework()}</TargetFramework>";
        File.WriteAllText(path, $"""
            <Project Sdk="{sdk}">
              <PropertyGroup>
                {targets}
                <UseMaui>{isMaui}</UseMaui>
                <UseWindowsForms>{isWindowsForms}</UseWindowsForms>
              </PropertyGroup>
            </Project>
            """);
        return path;
    }

    private static void SaveLayoutPreview(string artifacts)
    {
        using var form = new Form1 { WindowState = FormWindowState.Normal, ClientSize = new Size(1280, 700) };
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        form.Load -= typeof(Form1).GetMethod("Form1_Load", flags)!.CreateDelegate<EventHandler>(form);
        typeof(Form1).GetMethod("LoadReleaseList", flags)!.Invoke(form, [null]);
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
