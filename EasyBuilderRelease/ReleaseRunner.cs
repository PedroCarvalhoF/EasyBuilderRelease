using System.Xml.Linq;

namespace EasyBuilderRelease;

internal sealed partial class ReleaseRunner
{
    private static string ResolvePublishProject(ReleaseItem item)
    {
        if (!Path.GetExtension(item.ProjectFile).Equals(".slnx", StringComparison.OrdinalIgnoreCase))
        {
            return item.ProjectFile;
        }

        var solutionFile = Path.GetFullPath(item.ProjectFile);
        var solution = XDocument.Load(solutionFile);
        var expectedProject = item.Name + ".csproj";
        var project = solution.Descendants("Project")
            .Select(element => (string?)element.Attribute("Path"))
            .SingleOrDefault(path => string.Equals(Path.GetFileName(path), expectedProject, StringComparison.OrdinalIgnoreCase));
        if (project is null)
        {
            throw new InvalidDataException($"O projeto {expectedProject} não foi encontrado na solução {solutionFile}.");
        }

        return Path.GetFullPath(project, Path.GetDirectoryName(solutionFile)!);
    }

    private static ReleaseValidationResult ValidateProject(ReleaseKind kind, string projectFile)
    {
        if (string.IsNullOrWhiteSpace(projectFile))
        {
            return ReleaseValidationResult.Fail("Selecione um arquivo .csproj.");
        }

        if (!File.Exists(projectFile))
        {
            return ReleaseValidationResult.Fail($"Projeto nao encontrado: {projectFile}");
        }

        XDocument document;
        try
        {
            document = XDocument.Load(projectFile);
        }
        catch (Exception ex)
        {
            return ReleaseValidationResult.Fail($"Nao foi possivel ler o .csproj: {ex.Message}");
        }

        var sdk = document.Root?.Attribute("Sdk")?.Value ?? "";
        var values = document
            .Descendants()
            .Where(element => element.Name.LocalName is "TargetFramework" or "TargetFrameworks" or "UseMaui" or "UseWindowsForms")
            .GroupBy(element => element.Name.LocalName, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                group => group.Key,
                group => string.Join(";", group.Select(element => element.Value)),
                StringComparer.OrdinalIgnoreCase);

        var targetText = string.Join(";", values
            .Where(pair => pair.Key is "TargetFramework" or "TargetFrameworks")
            .Select(pair => pair.Value));

        var useMaui = values.TryGetValue("UseMaui", out var useMauiValue)
            && string.Equals(useMauiValue.Trim(), "true", StringComparison.OrdinalIgnoreCase);

        var useWindowsForms = values.TryGetValue("UseWindowsForms", out var useWindowsFormsValue)
            && string.Equals(useWindowsFormsValue.Trim(), "true", StringComparison.OrdinalIgnoreCase);

        if ((kind is ReleaseKind.MauiAndroid or ReleaseKind.MauiWindows) && !useMaui)
        {
            return ReleaseValidationResult.Fail($"{kind.DisplayName()} exige <UseMaui>true</UseMaui>.");
        }

        var requiresWebSdk = kind is ReleaseKind.Api or ReleaseKind.PrintServer or ReleaseKind.BlazorWeb
            or ReleaseKind.BeeonManagerBlazor or ReleaseKind.BeeonManagerBlazorRelease or ReleaseKind.BeeonManagerBlazorMonitoramento
            or ReleaseKind.AsaasApi or ReleaseKind.InfinitePayApi or ReleaseKind.MercadoPagoApi;
        if (requiresWebSdk && !sdk.Contains("Microsoft.NET.Sdk.Web", StringComparison.OrdinalIgnoreCase))
        {
            return ReleaseValidationResult.Fail($"{kind.DisplayName()} exige Project Sdk=\"Microsoft.NET.Sdk.Web\".");
        }

        if ((kind is ReleaseKind.WindowsForms or ReleaseKind.EasyIAGestor) && !useWindowsForms)
        {
            return ReleaseValidationResult.Fail($"{kind.DisplayName()} exige <UseWindowsForms>true</UseWindowsForms>.");
        }

        var expectedFramework = kind.TargetFramework();
        if (!targetText.Contains(expectedFramework, StringComparison.OrdinalIgnoreCase))
        {
            return ReleaseValidationResult.Fail($"{kind.DisplayName()} exige target {expectedFramework}.");
        }

        return ReleaseValidationResult.Success();
    }

    private static void ReportAndroidOutput(
        string outputDirectory,
        Action<string> writeSummaryLog)
    {
        var apks = Directory
            .EnumerateFiles(outputDirectory, "*.apk", SearchOption.AllDirectories)
            .Select(path => new FileInfo(path))
            .ToList();

        var signedApks = apks
            .Where(file => file.Name.Contains("-Signed", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (apks.Count == 0)
        {
            writeSummaryLog("MAUI Android: nenhum APK encontrado na saida.");
            return;
        }

        if (signedApks.Count == 0)
        {
            writeSummaryLog("MAUI Android: APK assinado nao encontrado. Arquivos de saida preservados.");
        }
        else
        {
            writeSummaryLog($"MAUI Android: {signedApks.Count} APK(s) assinado(s) na pasta de saida. Arquivos preservados.");
        }
    }

    private static void CopyPrinterServiceScript(
        string projectFile,
        string outputDirectory,
        Action<string> writeItemLog)
    {
        var projectDirectory = Path.GetDirectoryName(projectFile);
        if (projectDirectory is null)
        {
            return;
        }

        var serviceScript = Path.Combine(projectDirectory, "servico-impressao.bat");
        if (!File.Exists(serviceScript))
        {
            return;
        }

        var destination = Path.Combine(outputDirectory, Path.GetFileName(serviceScript));
        File.Copy(serviceScript, destination, overwrite: true);
        writeItemLog($"Copiado {Path.GetFileName(serviceScript)} para a pasta de release.");
    }
}
