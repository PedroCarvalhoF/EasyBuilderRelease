using System.Text;

namespace EasyBuilderRelease;

internal enum ReleaseKind
{
    MauiAndroid,
    MauiWindows,
    Api,
    PrintServer,
    BlazorWeb,
    WindowsForms,
    BeeonManagerBlazor,
    BeeonManagerBlazorRelease,
    EasyIAGestor,
    BeeonManagerBlazorMonitoramento,
    AsaasApi,
    InfinitePayApi,
    MercadoPagoApi
}

internal static class ReleaseKindExtensions
{
    public static string DisplayName(this ReleaseKind kind) => kind switch
    {
        ReleaseKind.MauiAndroid => "MAUI Android",
        ReleaseKind.MauiWindows => "MAUI Windows",
        ReleaseKind.Api => "API",
        ReleaseKind.PrintServer => "Servidor Impressao",
        ReleaseKind.BlazorWeb => "Blazor WebApp",
        ReleaseKind.WindowsForms => "Windows Forms",
        ReleaseKind.BeeonManagerBlazor => "BeeOn Manager Blazor",
        ReleaseKind.BeeonManagerBlazorRelease => "BeeOn Manager Blazor Release",
        ReleaseKind.EasyIAGestor => "EasyIAGestor",
        ReleaseKind.BeeonManagerBlazorMonitoramento => "BeeOn Manager Blazor Monitoramento",
        ReleaseKind.AsaasApi => "API Asaas",
        ReleaseKind.InfinitePayApi => "API InfinitePay",
        ReleaseKind.MercadoPagoApi => "API Mercado Pago",
        _ => kind.ToString()
    };

    public static string LogFileName(this ReleaseKind kind) => kind switch
    {
        ReleaseKind.MauiAndroid => "maui-android.log",
        ReleaseKind.MauiWindows => "maui-windows.log",
        ReleaseKind.Api => "api.log",
        ReleaseKind.PrintServer => "servidor-impressao.log",
        ReleaseKind.BlazorWeb => "blazor-webapp.log",
        ReleaseKind.WindowsForms => "windows-forms.log",
        ReleaseKind.BeeonManagerBlazor => "beeon-manager-blazor.log",
        ReleaseKind.BeeonManagerBlazorRelease => "beeon-manager-blazor-release.log",
        ReleaseKind.EasyIAGestor => "easyiagestor.log",
        ReleaseKind.BeeonManagerBlazorMonitoramento => "beeon-manager-blazor-monitoramento.log",
        ReleaseKind.AsaasApi => "asaas-api.log",
        ReleaseKind.InfinitePayApi => "infinitepay-api.log",
        ReleaseKind.MercadoPagoApi => "mercado-pago-api.log",
        _ => $"{kind}.log"
    };

    public static string TargetFramework(this ReleaseKind kind) => kind switch
    {
        ReleaseKind.MauiAndroid => "net10.0-android",
        ReleaseKind.MauiWindows => "net10.0-windows10.0.19041.0",
        ReleaseKind.PrintServer => "net9.0-windows",
        ReleaseKind.BlazorWeb or ReleaseKind.BeeonManagerBlazorRelease or ReleaseKind.BeeonManagerBlazorMonitoramento => "net9.0",
        ReleaseKind.Api or ReleaseKind.BeeonManagerBlazor or ReleaseKind.AsaasApi
            or ReleaseKind.InfinitePayApi or ReleaseKind.MercadoPagoApi => "net10.0",
        ReleaseKind.WindowsForms => "net9.0-windows",
        ReleaseKind.EasyIAGestor => "net10.0-windows",
        _ => ""
    };

    public static IReadOnlyList<string> BuildDotnetArguments(
        this ReleaseKind kind,
        string projectFile,
        string outputDirectory)
    {
        var args = new List<string>
        {
            "publish",
            projectFile,
            "-c",
            "Release",
            "-f",
            kind.TargetFramework()
        };

        switch (kind)
        {
            case ReleaseKind.MauiAndroid:
                args.Add("-p:AndroidPackageFormat=apk");
                break;
            case ReleaseKind.MauiWindows:
                args.Add("-p:WindowsPackageType=None");
                args.Add("-p:RuntimeIdentifierOverride=win10-x64");
                break;
            case ReleaseKind.PrintServer:
            case ReleaseKind.WindowsForms:
            case ReleaseKind.EasyIAGestor:
                args.Add("--runtime");
                args.Add("win-x64");
                args.Add("--self-contained");
                args.Add("true");
                break;
        }

        args.Add("-o");
        args.Add(outputDirectory);
        args.Add("--nologo");
        args.Add("--verbosity");
        args.Add("normal");
        args.Add("/m");
        return args;
    }

    public static string ToCommandText(this IReadOnlyList<string> arguments)
    {
        var builder = new StringBuilder("dotnet");
        foreach (var argument in arguments)
        {
            builder.Append(' ');
            builder.Append(Quote(argument));
        }

        return builder.ToString();
    }

    private static string Quote(string value)
    {
        if (value.Length == 0)
        {
            return "\"\"";
        }

        return value.Any(char.IsWhiteSpace)
            ? $"\"{value.Replace("\"", "\\\"")}\""
            : value;
    }
}
