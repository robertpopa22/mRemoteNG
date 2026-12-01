using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using mRemoteNG.Resources.Language;
using mRemoteNG.Tree.Smart;
using mRemoteNG.UI.Controls;
using mRemoteNG.UI.Menu;
using NUnit.Framework;

namespace mRemoteNGTests.UI.Menu.msMain
{
    [TestFixture]
    [Apartment(ApartmentState.STA)]
    public class FrenchMenuLocalizationTests
    {
        private static readonly string[] ExpectedMultiSshButtons = ["Charger un script", "Panneau actif"];
        private CultureInfo? _previousLanguageCulture;
        private CultureInfo _previousUiCulture = null!;

        [SetUp]
        public void SetUp()
        {
            _previousLanguageCulture = Language.Culture;
            _previousUiCulture = Thread.CurrentThread.CurrentUICulture;
            var french = CultureInfo.GetCultureInfo("fr-FR");
            Language.Culture = french;
            Thread.CurrentThread.CurrentUICulture = french;
        }

        [TearDown]
        public void TearDown()
        {
            Language.Culture = _previousLanguageCulture;
            Thread.CurrentThread.CurrentUICulture = _previousUiCulture;
        }

        [Test]
        public void MainMenus_TranslateAllCaptionsInFrenchWithoutBlankEntries()
        {
            using var fileMenu = new FileMenu();
            using var sessionsMenu = new SessionsMenu();
            using var viewMenu = new ViewMenu();
            using var toolsMenu = new ToolsMenu();
            using var helpMenu = new HelpMenu();

            fileMenu.ApplyLanguage();
            sessionsMenu.ApplyLanguage();
            viewMenu.ApplyLanguage();
            toolsMenu.ApplyLanguage();
            helpMenu.ApplyLanguage();

            var menus = new ToolStripMenuItem[] { fileMenu, sessionsMenu, viewMenu, toolsMenu, helpMenu };
            var allItems = menus.SelectMany(m => Flatten(m.DropDownItems)).Where(i => i is not ToolStripSeparator).ToList();

            Assert.That(allItems.Where(i => string.IsNullOrWhiteSpace(i.Text)), Is.Empty, "no menu item may be blank in fr-FR");

            var captions = allItems.Select(i => i.Text).ToList();
            Assert.Multiple(() =>
            {
                Assert.That(captions, Does.Contain("Connexions récentes"));
                Assert.That(captions, Does.Contain("Session suivante"));
                Assert.That(captions, Does.Contain("Session précédente"));
                Assert.That(captions, Does.Contain("Connexions actives"));
                Assert.That(captions, Does.Contain("Charger une disposition"));
                Assert.That(captions, Does.Contain("Enregistrer la disposition..."));
                Assert.That(captions, Does.Contain("Mode présentation"));
                Assert.That(captions, Does.Contain("Transfert de fichiers SSH..."));
                Assert.That(captions, Does.Contain("Outils externes..."));
                Assert.That(captions, Does.Contain("Scan de ports..."));
                Assert.That(captions, Does.Contain("Testeur de connexion"));
                Assert.That(captions, Does.Contain("Rechercher dans la session"));
                Assert.That(captions, Does.Contain("Importation rapide"));
                Assert.That(captions, Does.Contain("Guide des fonctionnalités du fork"));
                Assert.That(captions, Does.Contain("Raccourcis clavier..."));
                Assert.That(captions, Does.Contain("Générer une archive de diagnostic"));
                Assert.That(captions, Does.Contain("Soutenir l'association Geseidl"));
            });
        }

        [Test]
        public void ContextMenuToolstripsAndSmartGroups_TranslateCaptionsInFrench()
        {
            using var contextMenu = new ConnectionContextMenu(null!);
            using var quickConnect = new QuickConnectToolStrip();
            using var multiSsh = new MultiSshToolStrip();
            quickConnect.ApplyLanguage();
            multiSsh.ApplyLanguage();

            var contextCaptions = Flatten(contextMenu.Items)
                .Where(i => i is not ToolStripSeparator)
                .Select(i => i.Text)
                .ToList();

            var smartRoot = new SmartGroupRoot();
            var connected = new ConnectedGroupNode();
            var recent = new RecentGroupNode();

            Assert.Multiple(() =>
            {
                Assert.That(contextCaptions, Does.Contain("Plein écran fenêtré"));
                Assert.That(contextCaptions, Does.Contain("Coller"));
                Assert.That(contextCaptions, Does.Contain("Ajouter aux favoris"));
                Assert.That(contextCaptions, Does.Contain("Effacer les identifiants RDP en cache"));
                Assert.That(quickConnect.Items.OfType<ToolStripLabel>().First().Text, Is.EqualTo("Connexion rapide"));
                Assert.That(multiSsh.Items.OfType<ToolStripButton>().Select(b => b.Text),
                    Is.EquivalentTo(ExpectedMultiSshButtons));
                Assert.That(smartRoot.Name, Is.EqualTo("Groupes intelligents"));
                Assert.That(connected.Name, Is.EqualTo("Connectées"));
                Assert.That(recent.Name, Is.EqualTo("Récentes"));
            });
        }

        private static IEnumerable<ToolStripItem> Flatten(ToolStripItemCollection items)
        {
            foreach (ToolStripItem item in items)
            {
                yield return item;
                if (item is ToolStripDropDownItem dropDown && dropDown.HasDropDownItems)
                {
                    foreach (ToolStripItem child in Flatten(dropDown.DropDownItems))
                        yield return child;
                }
            }
        }
    }
}
