using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml.Linq;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Innovayse.Plugins.PayU.Tests.Support;

namespace Innovayse.Plugins.PayU.Tests;

/// <summary>plugin.json against the code it points at.</summary>
public sealed class ManifestTests
{
    private static readonly JsonSerializerOptions ManifestJson = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private static PluginManifest ReadManifest()
    {
        var text = RepositoryFiles.ManifestText();
        return JsonSerializer.Deserialize<PluginManifest>(text, ManifestJson) ?? throw new InvalidDataException("plugin.json is empty.");
    }

    [Fact]
    public void Manifest_IsAPaymentPluginWhoseEntryPointIsThePlugin()
    {
        var manifest = ReadManifest();

        Assert.Equal(PluginType.Payment, manifest.Type);
        Assert.Equal(PayUPaymentPlugin.PluginId, manifest.Id);
        Assert.Equal(typeof(PayUPaymentPlugin).FullName, manifest.EntryPoint);
        Assert.Contains(PluginCapabilities.Endpoints, manifest.Capabilities);
    }

    [Fact]
    public void Callbacks_AreValidAndMatchTheRoutesServed()
    {
        var manifest = ReadManifest();

        Assert.Empty(manifest.Api.CallbackProblems());
        Assert.Equal(new[] { "/return", "/webhook" }, manifest.Api.Callbacks.Select(c => c.Path).OrderBy(p => p, StringComparer.Ordinal));
    }

    [Fact]
    public void Credentials_AreSecretSettings()
    {
        var settings = ReadManifest().Settings.ToDictionary(s => s.Key);

        Assert.Equal(PluginSettingType.Secret, settings["salt"].Type);
        Assert.Equal(PluginSettingType.Secret, settings["merchantKey"].Type);
    }

    [Fact]
    public void Manifest_VersionEqualsTheProjectVersion()
    {
        var project = XDocument.Load(RepositoryFiles.ProjectPath("Innovayse.Plugins.PayU.csproj"));

        Assert.Equal(project.Descendants("Version").Single().Value, ReadManifest().Version);
    }
}
