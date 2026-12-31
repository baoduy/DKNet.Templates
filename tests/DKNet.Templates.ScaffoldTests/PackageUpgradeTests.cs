using System.Xml.Linq;

namespace DKNet.Templates.ScaffoldTests;

/// <summary>
/// DRK-2729 §5, the <c>@unit</c> package-upgrade scenarios: the template's pins move to the newest stable versions
/// that run on .NET 10, the unused StyleCop analyzer stays off, the SDK setting is unchanged, no Microsoft platform
/// package moves to .NET 11, and the Aspire AppHost SDK stays on the same release as the Aspire hosting pins.
/// </summary>
public class PackageUpgradeTests
{
    #region Fields

    private static readonly string[] MicrosoftPlatformPrefixes =
        ["Microsoft.AspNetCore.", "Microsoft.EntityFrameworkCore", "Microsoft.Extensions.", "Microsoft.Bcl."];

    #endregion

    #region Methods

    /// <summary>"The template pins the agreed package versions".</summary>
    [Theory]
    [InlineData("DKNet.FluentValidation.Extensions", "13.6.0")]
    [InlineData("DKNet.AspCore.Extensions", "13.6.0")]
    [InlineData("DKNet.EfCore.Specifications", "13.6.0")]
    [InlineData("Microsoft.Extensions.Caching.Hybrid", "10.11.1")]
    [InlineData("Npgsql.EntityFrameworkCore.PostgreSQL", "10.0.4")]
    [InlineData("Aspire.Hosting.PostgreSQL", "17.0.2")]
    [InlineData("Aspire.Hosting.Redis", "17.0.2")]
    [InlineData("Refit", "18.2.1")]
    [InlineData("Scalar.AspNetCore", "3.6.0")]
    [InlineData("OwaspHeaders.Core", "11.0.0")]
    [InlineData("Refit.HttpClientFactory", "18.2.1")]
    [InlineData("OpenTelemetry", "1.22.0")]
    [InlineData("OpenTelemetry.Exporter.Console", "1.22.0")]
    [InlineData("OpenTelemetry.Exporter.OpenTelemetryProtocol", "1.22.0")]
    [InlineData("OpenTelemetry.Extensions.Hosting", "1.22.0")]
    [InlineData("OpenTelemetry.Instrumentation.AspNetCore", "1.22.0")]
    [InlineData("OpenTelemetry.Instrumentation.Http", "1.22.0")]
    [InlineData("SlimMessageBus.Host.AzureServiceBus", "3.6.1")]
    [InlineData("SlimMessageBus.Host.Memory", "3.6.1")]
    [InlineData("SlimMessageBus.Host.Serialization.SystemTextJson", "3.6.1")]
    [InlineData("Mapster.DependencyInjection", "10.0.15")]
    [InlineData("Microsoft.Azure.AppConfiguration.AspNetCore", "8.6.1")]
    [InlineData("Testcontainers.PostgreSql", "4.17.0")]
    [InlineData("Microsoft.NET.Test.Sdk", "18.13.0")]
    [InlineData("coverlet.collector", "10.1.1")]
    [InlineData("NUnit.Analyzers", "4.16.0")]
    [InlineData("NUnit3TestAdapter", "6.4.0")]
    [InlineData("xunit.v3.mtp-off", "4.0.4")]
    [InlineData("xunit.runner.visualstudio", "4.0.2")]
    [InlineData("YamlDotNet", "18.1.2")]
    public void ThePinForAPackage_IsTheAgreedVersion(string package, string version)
    {
        var pins = ActivePins().Where(p => p.Package == package).Select(p => p.Version).ToArray();

        pins.ShouldBe([version], $"pin for {package}");
    }

    /// <summary>"The unused StyleCop analyzer stays off".</summary>
    [Fact]
    public void StyleCopAnalyzers_IsUsedByNoProject_AndItsEntryStaysCommentedOut()
    {
        var props = LoadDirectoryPackagesProps();
        var csprojFiles = Directory.GetFiles(AppSettingsScanner.SrcDir(), "*.csproj", SearchOption.AllDirectories);
        csprojFiles.ShouldNotBeEmpty();

        ActivePins().ShouldNotContain(p => p.Package == "StyleCop.Analyzers");
        csprojFiles
            .SelectMany(file => XDocument.Load(file).Descendants("PackageReference"))
            .Select(e => e.Attribute("Include")?.Value ?? "")
            .ShouldNotContain("StyleCop.Analyzers");
        props.DescendantNodes().OfType<XComment>()
            .ShouldContain(c => c.Value.Trim() == "<PackageVersion Include=\"StyleCop.Analyzers\" Version=\"1.2.0-beta.556\">");
    }

    /// <summary>"The SDK setting is unchanged".</summary>
    [Fact]
    public void GlobalJson_StillAsksForSdk10_0_0_AndRollsForwardAsToday()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppSettingsScanner.SrcDir(), "global.json")));
        var sdk = doc.RootElement.GetProperty("sdk");

        sdk.GetProperty("version").GetString().ShouldBe("10.0.0");
        sdk.GetProperty("rollForward").GetString().ShouldBe("latestMajor");
    }

    /// <summary>"No Microsoft platform package moves to .NET 11".</summary>
    [Fact]
    public void EveryMicrosoftPlatformPin_IsOnThe10xLine()
    {
        var platformPins = ActivePins()
            .Where(p => MicrosoftPlatformPrefixes.Any(prefix => p.Package.StartsWith(prefix, StringComparison.Ordinal)))
            .ToArray();
        platformPins.ShouldNotBeEmpty();

        var offenders = platformPins.Where(p => !p.Version.StartsWith("10.", StringComparison.Ordinal))
            .Select(p => $"{p.Package} {p.Version}")
            .ToArray();

        offenders.ShouldBeEmpty();
    }

    /// <summary>§3 row 2: the AppHost's <c>Aspire.AppHost.Sdk</c> version is the version of the Aspire hosting pins.</summary>
    [Fact]
    public void AspireAppHostSdk_IsOnTheSameVersionAsTheAspireHostingPins()
    {
        var appHost = XDocument.Load(Path.Combine(
            AppSettingsScanner.SrcDir(), "ApiEndpoints", "Minimal.AppHost", "Minimal.AppHost.csproj"));
        var sdk = appHost.Root!.Attribute("Sdk")!.Value;
        sdk.ShouldStartWith("Aspire.AppHost.Sdk/");
        var hostingVersions = ActivePins()
            .Where(p => p.Package.StartsWith("Aspire.Hosting.", StringComparison.Ordinal))
            .Select(p => p.Version)
            .Distinct()
            .ToArray();

        hostingVersions.ShouldBe([sdk["Aspire.AppHost.Sdk/".Length..]]);
    }

    private static XDocument LoadDirectoryPackagesProps() =>
        XDocument.Load(Path.Combine(AppSettingsScanner.SrcDir(), "Directory.Packages.props"));

    private static (string Package, string Version)[] ActivePins()
    {
        var pins = LoadDirectoryPackagesProps().Descendants("PackageVersion")
            .Select(e => (e.Attribute("Include")?.Value ?? "", e.Attribute("Version")?.Value ?? ""))
            .ToArray();
        pins.ShouldNotBeEmpty();
        return pins;
    }

    #endregion
}
