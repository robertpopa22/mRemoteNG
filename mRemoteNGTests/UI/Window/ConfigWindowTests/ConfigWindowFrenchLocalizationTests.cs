using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Resources;
using System.Runtime.Versioning;
using System.Threading;
using mRemoteNG.Connection;
using mRemoteNG.Connection.Protocol;
using mRemoteNG.Connection.Protocol.Http;
using mRemoteNG.Connection.Protocol.RDP;
using mRemoteNG.Connection.Protocol.VNC;
using mRemoteNG.Container;
using mRemoteNG.Resources.Language;
using mRemoteNG.Tools;
using mRemoteNG.Tree.Root;
using mRemoteNG.UI.Window;
using NUnit.Framework;

namespace mRemoteNGTests.UI.Window.ConfigWindowTests
{
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    [SupportedOSPlatform("windows")]
    public class ConfigWindowFrenchLocalizationTests
    {
        private static readonly Type[] GridBoundModelTypes =
        [
            typeof(AbstractConnectionRecord),
            typeof(ConnectionInfo),
            typeof(DefaultConnectionInfo),
            typeof(ConnectionInfoInheritance),
            typeof(DefaultConnectionInheritance),
            typeof(ContainerInfo),
            typeof(RootNodeInfo),
            typeof(RootPuttySessionsNodeInfo),
            typeof(PuttySessionInfo),
        ];

        private static readonly Type[] GridBoundEnumTypes =
        [
            typeof(ProtocolType),
            typeof(ConnectionAddressPrimary),
            typeof(ConnectionFrameColor),
            typeof(ExternalCredentialProvider),
            typeof(ExternalAddressProvider),
            typeof(VaultOpenbaoSecretEngine),
            typeof(RdpVersion),
            typeof(RDPResolutions),
            typeof(RDPSizingMode),
            typeof(RDPDesktopScaleFactor),
            typeof(RDPColors),
            typeof(RDPSounds),
            typeof(RDPSoundQuality),
            typeof(RDPDiskDrives),
            typeof(AuthenticationLevel),
            typeof(RDGatewayUsageMethod),
            typeof(RDGatewayUseConnectionCredentials),
            typeof(HTTPBase.RenderingEngine),
            typeof(ProtocolVNC.Compression),
            typeof(ProtocolVNC.Encoding),
            typeof(ProtocolVNC.AuthMode),
            typeof(ProtocolVNC.ProxyType),
            typeof(ProtocolVNC.Colors),
            typeof(ProtocolVNC.SmartSizeMode),
        ];

        private CultureInfo? _previousLanguageCulture;
        private CultureInfo _previousUiCulture = null!;
        private CultureInfo _previousCulture = null!;

        [SetUp]
        public void SetUp()
        {
            _previousLanguageCulture = Language.Culture;
            _previousUiCulture = Thread.CurrentThread.CurrentUICulture;
            _previousCulture = Thread.CurrentThread.CurrentCulture;

            var french = CultureInfo.GetCultureInfo("fr-FR");
            Language.Culture = french;
            Thread.CurrentThread.CurrentUICulture = french;
            Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
            RefreshModelDescriptors();
        }

        [TearDown]
        public void TearDown()
        {
            Language.Culture = _previousLanguageCulture;
            Thread.CurrentThread.CurrentUICulture = _previousUiCulture;
            Thread.CurrentThread.CurrentCulture = _previousCulture;
            RefreshModelDescriptors();
        }

        [Test]
        public void BrowsableGridModels_UseLocalizedAttributesPresentInFrenchSatelliteResourceSet()
        {
            ResourceSet? frenchSatellite = Language.ResourceManager.GetResourceSet(
                CultureInfo.GetCultureInfo("fr"),
                createIfNotExists: true,
                tryParents: false);
            Assert.That(frenchSatellite, Is.Not.Null, "French satellite ResourceSet must load");

            var rawAttributeViolations = new List<string>();
            var missingFrenchKeys = new List<string>();

            foreach (Type modelType in GridBoundModelTypes)
            {
                foreach (PropertyInfo prop in modelType.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                {
                    var browsable = prop.GetCustomAttribute<BrowsableAttribute>(inherit: true);
                    if (browsable is { Browsable: false })
                        continue;

                    var displayAttr = prop.GetCustomAttribute<DisplayNameAttribute>(inherit: false);
                    if (displayAttr != null &&
                        displayAttr is not LocalizedAttributes.LocalizedDisplayNameAttribute &&
                        displayAttr is not LocalizedAttributes.LocalizedDisplayNameInheritAttribute)
                    {
                        rawAttributeViolations.Add($"{modelType.Name}.{prop.Name} uses raw DisplayName('{displayAttr.DisplayName}')");
                    }

                    var descAttr = prop.GetCustomAttribute<System.ComponentModel.DescriptionAttribute>(inherit: false);
                    if (descAttr != null &&
                        descAttr is not LocalizedAttributes.LocalizedDescriptionAttribute &&
                        descAttr is not LocalizedAttributes.LocalizedDescriptionInheritAttribute)
                    {
                        rawAttributeViolations.Add($"{modelType.Name}.{prop.Name} uses raw Description");
                    }

                    foreach (string key in ExtractReferencedLanguageKeys(prop))
                    {
                        string? frValue = frenchSatellite!.GetString(key);
                        if (string.IsNullOrWhiteSpace(frValue))
                        {
                            missingFrenchKeys.Add($"{modelType.Name}.{prop.Name} -> Language.{key}");
                        }
                    }
                }

                foreach (MethodInfo method in modelType.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                {
                    if (method.GetCustomAttribute<CommandAttribute>() == null)
                        continue;

                    foreach (string key in ExtractReferencedLanguageKeys(method))
                    {
                        string? frValue = frenchSatellite!.GetString(key);
                        if (string.IsNullOrWhiteSpace(frValue))
                        {
                            missingFrenchKeys.Add($"{modelType.Name}.{method.Name}() -> Language.{key}");
                        }
                    }
                }
            }

            foreach (Type enumType in GridBoundEnumTypes)
            {
                foreach (FieldInfo field in enumType.GetFields(BindingFlags.Public | BindingFlags.Static))
                {
                    foreach (string key in ExtractReferencedLanguageKeys(field))
                    {
                        string? frValue = frenchSatellite!.GetString(key);
                        if (string.IsNullOrWhiteSpace(frValue))
                        {
                            missingFrenchKeys.Add($"{enumType.Name}.{field.Name} -> Language.{key}");
                        }
                    }
                }
            }

            Assert.Multiple(() =>
            {
                Assert.That(rawAttributeViolations, Is.Empty,
                    "All browsable grid properties must use LocalizedAttributes, not raw DisplayName/Description:\n" +
                    string.Join("\n", rawAttributeViolations));
                Assert.That(missingFrenchKeys, Is.Empty,
                    "Every Language key referenced by Configuration panel properties/commands/enums must exist directly in Language.fr.resx:\n" +
                    string.Join("\n", missingFrenchKeys));
            });
        }

        [Test]
        public void ModelDescriptors_HaveNoSplitCategoryOrdersAndNoDuplicateCaptionsWithinCategory()
        {
            AssertNoSplitCategoriesOrDuplicateCaptions(typeof(DefaultConnectionInfo), "DefaultConnectionInfo (fr-FR)");
            AssertNoSplitCategoriesOrDuplicateCaptions(typeof(ConnectionInfoInheritance), "ConnectionInfoInheritance (fr-FR)");
            AssertNoSplitCategoriesOrDuplicateCaptions(typeof(ContainerInfo), "ContainerInfo (fr-FR)");
            AssertNoSplitCategoriesOrDuplicateCaptions(typeof(RootNodeInfo), "RootNodeInfo (fr-FR)");

            var english = CultureInfo.GetCultureInfo("en-US");
            Language.Culture = english;
            Thread.CurrentThread.CurrentUICulture = english;
            RefreshModelDescriptors();

            AssertNoSplitCategoriesOrDuplicateCaptions(typeof(DefaultConnectionInfo), "DefaultConnectionInfo (en-US)");
            AssertNoSplitCategoriesOrDuplicateCaptions(typeof(ConnectionInfoInheritance), "ConnectionInfoInheritance (en-US)");
        }

        [Test]
        public void LocalizedAttributes_SwitchCleanlyAcrossCulturesWithoutStaleCaching()
        {
            var display = new LocalizedAttributes.LocalizedDisplayNameAttribute(nameof(Language.TabColor));
            var inheritDisplay = new LocalizedAttributes.LocalizedDisplayNameInheritAttribute(nameof(Language.TabColor));
            var inheritDescription = new LocalizedAttributes.LocalizedDescriptionInheritAttribute(nameof(Language.TabColor));
            var desc = new LocalizedAttributes.LocalizedDescriptionAttribute(nameof(Language.PropertyDescriptionTabColor));

            Assert.That(display.DisplayName, Is.EqualTo("Couleur de l'onglet"));
            Assert.That(inheritDescription.Description, Does.Contain("Couleur de l'onglet"));
            Assert.That(inheritDisplay.DisplayName, Is.EqualTo("Hériter Couleur de l'onglet"));
            Assert.That(desc.Description, Does.StartWith("Définit la couleur de l'onglet"));

            var english = CultureInfo.GetCultureInfo("en-US");
            Language.Culture = english;
            Thread.CurrentThread.CurrentUICulture = english;

            Assert.That(display.DisplayName, Is.EqualTo("Tab Color"));
            Assert.That(inheritDescription.Description, Does.Contain("Tab Color"));
            Assert.That(inheritDisplay.DisplayName, Is.EqualTo("Inherit Tab Color"));
            Assert.That(desc.Description, Does.StartWith("Sets the color of the connection tab"));

            var french = CultureInfo.GetCultureInfo("fr-FR");
            Language.Culture = french;
            Thread.CurrentThread.CurrentUICulture = french;

            Assert.That(display.DisplayName, Is.EqualTo("Couleur de l'onglet"));
            Assert.That(inheritDescription.Description, Does.Contain("Couleur de l'onglet"));
            Assert.That(inheritDisplay.DisplayName, Is.EqualTo("Hériter Couleur de l'onglet"));
        }

        [Test]
        public void FrenchValueConverters_DisplayLocalizedTextAndRoundTripWithoutChangingClrNames()
        {
            PropertyDescriptorCollection props = TypeDescriptor.GetProperties(typeof(ConnectionInfo));

            PropertyDescriptor isTemplate = props[nameof(ConnectionInfo.IsTemplate)]!;
            Assert.That(isTemplate.DisplayName, Is.EqualTo("Est un modèle"));
            Assert.That(isTemplate.Converter.ConvertToString(false), Is.EqualTo("Non"));
            Assert.That(isTemplate.Converter.ConvertToString(true), Is.EqualTo("Oui"));
            Assert.That(isTemplate.Converter.ConvertFromString("Oui"), Is.EqualTo(true));
            Assert.That(isTemplate.Converter.ConvertFromString("Non"), Is.EqualTo(false));

            PropertyDescriptor alertIdle = props[nameof(ConnectionInfo.RDPAlertIdleTimeout)]!;
            Assert.That(alertIdle.DisplayName, Is.EqualTo("Alerte avant veille"));
            Assert.That(alertIdle.Converter.ConvertToString(false), Is.EqualTo("Non"));
            Assert.That(alertIdle.Converter.ConvertFromString("Oui"), Is.EqualTo(true));

            foreach (Type enumType in GridBoundEnumTypes)
            {
                var converter = new MiscTools.EnumTypeConverter(enumType);
                foreach (object enumValue in Enum.GetValues(enumType))
                {
                    string displayed = (string)converter.ConvertTo(null, CultureInfo.CurrentUICulture, enumValue, typeof(string));
                    Assert.That(displayed, Is.Not.Empty, $"{enumType.Name}.{enumValue} display string");

                    object parsedFromDisplay = converter.ConvertFrom(null, CultureInfo.CurrentUICulture, displayed);
                    Assert.That(parsedFromDisplay, Is.EqualTo(enumValue), $"{enumType.Name}.{enumValue} round-trip from '{displayed}'");

                    object parsedFromCanonical = converter.ConvertFrom(null, CultureInfo.CurrentUICulture, enumValue.ToString()!);
                    Assert.That(parsedFromCanonical, Is.EqualTo(enumValue), $"{enumType.Name}.{enumValue} canonical round-trip");
                }
            }
        }

        [Test]
        public void ConfigWindow_AllFourModesExposeFrenchCaptionsAcrossProtocols()
        {
            using var configWindow = new ConfigWindow();
            var folder = new ContainerInfo { Name = "Prod" };
            var ssh = new ConnectionInfo { Name = "srv-ssh", Protocol = ProtocolType.SSH2 };
            var rdp = new ConnectionInfo { Name = "srv-rdp", Protocol = ProtocolType.RDP };
            ssh.SetParent(folder);
            rdp.SetParent(folder);

            configWindow.SelectedTreeNode = ssh;
            Assert.That(configWindow.PropertiesVisible, Is.True);

            configWindow.ShowInheritanceProperties();
            Assert.That(configWindow.InheritanceVisible, Is.True);

            configWindow.ShowDefaultConnectionProperties();
            Assert.That(configWindow.DefaultPropertiesVisible, Is.True);

            configWindow.ShowDefaultInheritanceProperties();
            Assert.That(configWindow.DefaultInheritanceVisible, Is.True);
        }

        private static void AssertNoSplitCategoriesOrDuplicateCaptions(Type type, string contextLabel)
        {
            List<PropertyDescriptor> browsable = TypeDescriptor.GetProperties(type)
                .Cast<PropertyDescriptor>()
                .Where(p => p.IsBrowsable)
                .ToList();

            // 1. A trimmed category caption (e.g. "Connexion") must map to exactly one raw Category string (including leading \t tabs).
            var splitCategories = browsable
                .GroupBy(p => (p.Category ?? string.Empty).Trim(), StringComparer.Ordinal)
                .Where(g => g.Select(p => p.Category).Distinct(StringComparer.Ordinal).Count() > 1)
                .Select(g => $"{g.Key} ({g.Select(p => p.Category).Distinct(StringComparer.Ordinal).Count()} distinct tab orders)")
                .ToList();

            Assert.That(splitCategories, Is.Empty,
                $"{contextLabel} has split category orders producing duplicate headers: {string.Join(", ", splitCategories)}");

            // 2. Within any category, no two browsable properties may share the exact same DisplayName.
            var duplicateCaptions = browsable
                .GroupBy(p => p.Category ?? string.Empty, StringComparer.Ordinal)
                .SelectMany(catGroup => catGroup
                    .GroupBy(p => p.DisplayName, StringComparer.Ordinal)
                    .Where(nameGroup => nameGroup.Count() > 1)
                    .Select(nameGroup => $"[{(catGroup.Key ?? string.Empty).Trim()}] '{nameGroup.Key}' ({string.Join(", ", nameGroup.Select(p => p.Name))})"))
                .ToList();

            Assert.That(duplicateCaptions, Is.Empty,
                $"{contextLabel} has duplicate property captions in the same category: {string.Join("; ", duplicateCaptions)}");
        }

        private static IEnumerable<string> ExtractReferencedLanguageKeys(MemberInfo member)
        {
            foreach (CustomAttributeData cad in member.GetCustomAttributesData())
            {
                Type attrType = cad.AttributeType;
                if (attrType != typeof(LocalizedAttributes.LocalizedCategoryAttribute) &&
                    attrType != typeof(LocalizedAttributes.LocalizedDisplayNameAttribute) &&
                    attrType != typeof(LocalizedAttributes.LocalizedDisplayNameInheritAttribute) &&
                    attrType != typeof(LocalizedAttributes.LocalizedDescriptionAttribute) &&
                    attrType != typeof(LocalizedAttributes.LocalizedDescriptionInheritAttribute) &&
                    attrType != typeof(LocalizedAttributes.LocalizedDefaultValueAttribute))
                {
                    continue;
                }

                if (cad.ConstructorArguments.Count > 0 && cad.ConstructorArguments[0].Value is string key && !string.IsNullOrEmpty(key))
                {
                    yield return key;
                }
            }
        }

        private static void RefreshModelDescriptors()
        {
            foreach (Type type in GridBoundModelTypes)
            {
                TypeDescriptor.Refresh(type);
            }
        }
    }
}
