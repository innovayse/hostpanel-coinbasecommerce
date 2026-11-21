using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml.Linq;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Application;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests;

/// <summary>
/// The shipped <c>plugin.json</c>: it must read as the SDK's manifest and agree with the code.
/// </summary>
public sealed class PluginManifestTests
{
    /// <summary>
    /// The SVG namespace every plugin icon is in.
    /// </summary>
    private const string SvgNamespace = "http://www.w3.org/2000/svg";

    /// <summary>
    /// The XML namespace of namespace declarations, whose values may name addresses.
    /// </summary>
    private const string XmlnsNamespace = "http://www.w3.org/2000/xmlns/";

    /// <summary>
    /// Reads the manifest the way the SDK types describe it: camelCase names, enum names in any case.
    /// </summary>
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>
    /// Loads the manifest copied next to the test assembly.
    /// </summary>
    /// <returns>The manifest.</returns>
    private static PluginManifest Load()
    {
        var text = File.ReadAllText(RepositoryFiles.BuiltManifestPath());
        return JsonSerializer.Deserialize<PluginManifest>(text, Options)
            ?? throw new InvalidOperationException("The manifest is empty.");
    }

    /// <summary>
    /// The manifest declares version 2, a payment plugin, and the id the code reads its settings under.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresAV2PaymentPlugin()
    {
        var manifest = Load();

        Assert.Equal(2, manifest.ManifestVersion);
        Assert.Equal(PluginType.Payment, manifest.Type);
        Assert.Equal(CoinbaseCommercePaymentGateway.PluginId, manifest.Id);
        Assert.Matches("^[a-z0-9-]{1,64}$", manifest.Id);
        Assert.Equal("1.0", manifest.SdkVersion);
        Assert.True(manifest.ShowInIntegrations);
    }

    /// <summary>
    /// The manifest declares the endpoints capability and exactly one route, the public webhook the gateway answers
    /// through <see cref="IPluginEndpoints"/>: a post that needs no permission, is not streamed and is the route the
    /// handler answers.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresTheWebhookRouteAndTheEndpointsCapability()
    {
        var manifest = Load();

        Assert.Equal(new[] { PluginCapabilities.Endpoints }, manifest.Capabilities.ToArray());
        var route = Assert.Single(manifest.Api.Callbacks);
        Assert.Equal(PluginRouteMethod.Post, route.Method);
        Assert.Equal(CoinbaseCommerceWebhooks.Route, route.Path);
        Assert.Null(route.Permission);
        Assert.False(route.Streaming);
        Assert.Empty(manifest.Api.CallbackProblems());
        Assert.Empty(manifest.Api.Client);
        Assert.Empty(manifest.Api.Admin);
        Assert.True(typeof(IPluginEndpoints).IsAssignableFrom(typeof(CoinbaseCommercePaymentGateway)));
    }

    /// <summary>
    /// The gateway claims the cancel and the status capabilities: an open checkout is deactivated on request, and the
    /// admin's Test Connection makes a real call.
    /// </summary>
    [Fact]
    public void Gateway_IsAPaymentCancelPluginWithAStatusReport()
    {
        Assert.True(typeof(IPaymentCancelPlugin).IsAssignableFrom(typeof(CoinbaseCommercePaymentGateway)));
        Assert.True(typeof(IPluginStatus).IsAssignableFrom(typeof(CoinbaseCommercePaymentGateway)));
    }

    /// <summary>
    /// The plugin compiles against the SDK major the host requires.
    /// </summary>
    [Fact]
    public void Plugin_IsBuiltAgainstSdkThree()
    {
        var references = typeof(CoinbaseCommercePaymentGateway).Assembly.GetReferencedAssemblies();
        var sdk = references.Single(name => name.Name == "Hostpanel.Sdk");

        Assert.Equal(3, sdk.Version?.Major);
    }

    /// <summary>
    /// The entry point names the gateway class, and that class implements the payment contract.
    /// </summary>
    [Fact]
    public void Manifest_EntryPointIsThePaymentGateway()
    {
        var manifest = Load();

        var type = typeof(CoinbaseCommercePaymentGateway).Assembly.GetType(manifest.EntryPoint);

        Assert.Equal(typeof(CoinbaseCommercePaymentGateway), type);
        Assert.True(typeof(IPaymentPlugin).IsAssignableFrom(type));
    }

    /// <summary>
    /// The manifest version equals the assembly version, so a release cannot ship a stale manifest.
    /// </summary>
    [Fact]
    public void Manifest_VersionMatchesTheAssembly()
    {
        var assemblyVersion = typeof(CoinbaseCommercePaymentGateway).Assembly.GetName().Version
            ?? throw new InvalidOperationException("The assembly has no version.");
        var expected = new Version(assemblyVersion.Major, assemblyVersion.Minor, assemblyVersion.Build);

        Assert.Equal(Version.Parse(Load().Version), expected);
    }

    /// <summary>
    /// The settings are typed: the private key and the webhook secret are secrets, the key name is text, the mode and
    /// the currency are selects. The first four are required and the webhook secret is optional.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresTypedSettings()
    {
        var settings = Load().GetSettings().ToDictionary(s => s.Key);

        Assert.Equal(PluginSettingType.Secret, settings[CoinbaseCommerceConfigKeys.ApiKeySecret].Type);
        Assert.Equal(PluginSettingType.Text, settings[CoinbaseCommerceConfigKeys.ApiKeyName].Type);
        Assert.Equal(PluginSettingType.Select, settings[CoinbaseCommerceConfigKeys.Currency].Type);
        Assert.Equal(PluginSettingType.Secret, settings[CoinbaseCommerceConfigKeys.WebhookSecret].Type);
        Assert.All(
            settings.Values.Where(setting => setting.Key != CoinbaseCommerceConfigKeys.WebhookSecret),
            setting => Assert.True(setting.Required));
        Assert.False(settings[CoinbaseCommerceConfigKeys.WebhookSecret].Required);

        var mode = settings[CoinbaseCommerceConfigKeys.Mode];
        Assert.Equal(PluginSettingType.Select, mode.Type);
        Assert.Equal(new[] { "sandbox", "live" }, mode.Options.Select(o => o.Value).ToArray());
        Assert.Equal("sandbox", mode.Default);
    }

    /// <summary>
    /// The labels of the mode are text keys of the English locale, in every language, so the mode is shown in the
    /// language of the administrator.
    /// </summary>
    [Fact]
    public void Manifest_ModeLabelsAreLocalisedInEveryLanguage()
    {
        var manifest = Load();
        var mode = manifest.GetSettings().Single(s => s.Key == CoinbaseCommerceConfigKeys.Mode);

        foreach (var option in mode.Options)
        {
            foreach (var (name, texts) in manifest.Locales)
            {
                Assert.True(texts.ContainsKey(option.Label), $"The {name} locale has no text for {option.Label}.");
            }
        }
    }

    /// <summary>
    /// Every setting key the code reads is declared, and nothing is declared that the code ignores.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresExactlyTheKeysTheCodeReads()
    {
        var declared = Load().GetSettings().Select(s => s.Key).OrderBy(k => k, StringComparer.Ordinal).ToArray();
        var read = new[]
        {
            CoinbaseCommerceConfigKeys.Mode,
            CoinbaseCommerceConfigKeys.ApiKeyName,
            CoinbaseCommerceConfigKeys.ApiKeySecret,
            CoinbaseCommerceConfigKeys.Currency,
            CoinbaseCommerceConfigKeys.WebhookSecret,
        }.OrderBy(k => k, StringComparer.Ordinal).ToArray();

        Assert.Equal(read, declared);
    }

    /// <summary>
    /// Every currency the select offers is one the plugin knows, none twice, and the default is offered.
    /// </summary>
    [Fact]
    public void Manifest_OffersOnlyCurrenciesThePluginKnows()
    {
        var currency = Load().GetSettings().Single(s => s.Key == CoinbaseCommerceConfigKeys.Currency);
        var offered = currency.Options.Select(o => o.Value).ToList();

        Assert.Equal(offered.Count, offered.Distinct().Count());
        Assert.All(offered, alpha => Assert.NotNull(CoinbaseCommerceCurrencies.FromAlpha(alpha)));
        Assert.Contains(currency.Default, offered);
    }

    /// <summary>
    /// The select defaults are real options.
    /// </summary>
    [Fact]
    public void Manifest_SelectDefaultsAreOptions()
    {
        foreach (var setting in Load().GetSettings().Where(s => s.Type == PluginSettingType.Select))
        {
            Assert.Contains(setting.Default, setting.Options.Select(o => o.Value));
        }
    }

    /// <summary>
    /// English, Russian and Armenian define the same keys, none of them empty.
    /// </summary>
    [Fact]
    public void Manifest_DefinesTheSameTextKeysInEveryLanguage()
    {
        var locales = Load().Locales;

        Assert.Equal(new[] { "en", "hy", "ru" }, locales.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
        foreach (var (name, texts) in locales)
        {
            var expected = locales["en"].Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray();
            Assert.Equal(expected, texts.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
            Assert.All(
                texts.Values,
                text => Assert.False(string.IsNullOrWhiteSpace(text), $"A text of {name} is empty."));
        }
    }

    /// <summary>
    /// No text of any language holds a control character, a line break included, and the help of the private key shows
    /// the two characters backslash and n in every language, because that is what the key may be pasted with.
    /// </summary>
    [Fact]
    public void Manifest_TextsHoldNoControlCharacter_AndTheKeyHelpShowsTheEscapedLineBreak()
    {
        foreach (var (name, texts) in Load().Locales)
        {
            Assert.All(
                texts,
                pair => Assert.False(
                    pair.Value.Any(char.IsControl),
                    $"The {name} text {pair.Key} holds a control character."));
            Assert.Contains("\\n", texts["setting.apiKeySecret.help"], StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Every label and description of a setting is a text key that exists in the English locale.
    /// </summary>
    [Fact]
    public void Manifest_SettingTextsAreKeysOfTheEnglishLocale()
    {
        var manifest = Load();

        foreach (var setting in manifest.GetSettings())
        {
            Assert.Contains(setting.Label, manifest.Locales["en"].Keys);
            Assert.NotNull(setting.Description);
            Assert.Contains(setting.Description, manifest.Locales["en"].Keys);
        }
    }

    /// <summary>
    /// The manifest declares no external origin: the payer is redirected, and nothing is framed.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresNoExternalOrigins()
    {
        Assert.Empty(Load().ExternalOrigins);
    }

    /// <summary>
    /// The manifest names an icon inside the package, a hex colour for the fallback block, and the icon file ships and
    /// is a plain SVG: an <c>svg</c> root, no script, no event handler and no reference outside the document.
    /// </summary>
    [Fact]
    public void Manifest_IconIsAPlainSvgInsideThePackage()
    {
        using var manifest = JsonDocument.Parse(File.ReadAllText(RepositoryFiles.BuiltManifestPath()));
        var icon = manifest.RootElement.GetProperty("icon").GetString() ?? string.Empty;

        Assert.Equal("assets/icon.svg", icon);
        Assert.Matches("^#[0-9a-fA-F]{6}$", manifest.RootElement.GetProperty("color").GetString() ?? string.Empty);

        var path = Path.Combine(AppContext.BaseDirectory, icon);
        Assert.True(File.Exists(path), "The icon named by plugin.json must ship beside the manifest.");

        // XDocument.Load refuses a DTD by default, so an entity cannot pull in anything external.
        var root = XDocument.Load(path).Root ?? throw new InvalidOperationException("The icon has no root.");
        Assert.Equal("svg", root.Name.LocalName);
        Assert.Equal(SvgNamespace, root.Name.NamespaceName);

        var forbidden = new[]
        {
            "script", "foreignObject", "iframe", "object", "embed", "image", "a", "animate", "set",
        };
        foreach (var element in root.DescendantsAndSelf())
        {
            Assert.DoesNotContain(element.Name.LocalName, forbidden);
            foreach (var attribute in element.Attributes())
            {
                AssertAttributeIsInert(attribute);
            }
        }
    }

    /// <summary>
    /// Asserts that an attribute of the icon is no event handler, link or address.
    /// </summary>
    /// <param name="attribute">The attribute.</param>
    private static void AssertAttributeIsInert(XAttribute attribute)
    {
        var name = attribute.Name.LocalName;
        Assert.False(
            name.StartsWith("on", StringComparison.OrdinalIgnoreCase),
            $"Event handler {name} is not allowed.");
        if (name.Equals("href", StringComparison.OrdinalIgnoreCase))
        {
            Assert.StartsWith("#", attribute.Value, StringComparison.Ordinal);
        }

        if (name == "xmlns" || attribute.Name.NamespaceName == XmlnsNamespace)
        {
            return;
        }

        foreach (var scheme in new[] { "javascript:", "http:", "https:", "data:" })
        {
            Assert.DoesNotContain(scheme, attribute.Value, StringComparison.OrdinalIgnoreCase);
        }
    }
}
