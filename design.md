# mRemoteNG • Optical Glass 2027

**Optical Glass 2027 Light** și **Optical Glass 2027 Dark** formează tema implicită a aplicației. Identitatea vizuală pornește de la monograma din fibră optică aleasă pentru varianta **9.1**. Numărul 9.1 identifică propunerea grafică, iar 2027 identifică familia de teme. Versiunea executabilului se afișează separat.

![Monograma mR și numele aplicației](mRemoteNG/Resources/Header_dark.png)

## Alegerea temei

Un profil nou urmărește preferința Windows pentru aplicații. Windows întunecat activează **Dark**. Windows luminos sau o preferință absentă activează **Light**. Pictogramele se actualizează odată cu tema, inclusiv în panourile deschise.

Pentru o alegere manuală, deschide **File → Options... → Theme**, debifează **Match the Windows app theme**, alege tema și apasă **Apply**. Bifarea din nou a opțiunii reactivează preferința Windows. Aplicația păstrează alegerea manuală pentru următoarea dezactivare a sincronizării.

Profilurile cu o temă manuală păstrează selecția. Profilurile vechi care au setări de temă, dar nu au opțiunea de sincronizare, rămân pe selecție manuală. Temele anterioare și cele personalizate folosesc pictogramele corespunzătoare luminozității paletei active. Windows High Contrast are prioritate și folosește pictogramele universale.

## Aceeași fereastră în cele două teme

Capturi din aplicația Windows, cu o conexiune de test și panourile deschise în aceeași sesiune. Compară comenzile de lângă **Quick Connect**, căutarea din **Connections**, pictogramele paginilor din **Options** și butoanele din **Config**.

| Optical Glass 2027 Light | Optical Glass 2027 Dark |
| --- | --- |
| [![Captură Light](docs/design/optical-glass-light.png)](docs/design/optical-glass-light.png) | [![Captură Dark](docs/design/optical-glass-dark.png)](docs/design/optical-glass-dark.png) |

## Limbaj vizual

- **Fibrele optice** intră din stânga, desenează literele mR și se sting sub titlu. Păstrăm tranziția violet–albastru–cyan și reflexia discretă pentru ecranul de pornire și banner.
- **Suprafețele de lucru** au culori uniforme. Panourile, meniurile și listele folosesc diferențe de luminozitate și contururi subțiri. Zona de lucru a sesiunii rămâne liberă de elemente decorative.
- **Pictogramele** păstrează aceeași geometrie în ambele teme. Conturul identifică obiectul, iar accentul evidențiază acțiunea, de exemplu semnul plus pentru adăugare sau mânerul lupei pentru căutare.
- **Selecția** acoperă rândul cu o nuanță de violet. Focusul de tastatură primește un contur distinct. Culoarea unei stări se însoțește de un simbol sau de text.
- **Tipografia** respectă fontul și dimensiunea alese în aplicație. Păstrează spațiu pentru traduceri, diacritice, fonturi mărite și conturul de focus.

## Ferestre mici și text mare

La 800 × 600 și 24 pt, verifică în ambele teme toate cele șase meniuri cu Quick Connect activ, rădăcina, conexiunea selectată din tastatură, panoul Config și paleta din Opțiuni. Dimensiunea se referă la fereastra aplicației.

- Dacă meniul principal și Quick Connect împart același rând sus și nu mai încap, Quick Connect trece dedesubt. La lărgirea ferestrei, barele revin pe același rând. Pozițiile alese manual se păstrează la repornire.
- La crearea aspectului implicit, de la 18 pt în sus, arborele și Config primesc 37% din lățime, iar Config primește 39% din înălțimea panoului lateral. O împărțire salvată de utilizator are prioritate.
- În arbore, numele se împart pe cel mult patru rânduri în panourile înguste. Pentru denumiri mai lungi sau niveluri adânci rămâne disponibilă derularea orizontală.
- Config păstrează editorul nativ și fontul ales. Când nu încap ambele coloane, derulează orizontal pentru valori și vertical pentru ajutor.
- Când spațiul este limitat, navigarea din Opțiuni afișează pictograme cu denumiri la trecerea mouse-ului. Paleta așază codul hexazecimal sub etichetă, lângă mostra de culoare. Pentru culorile semitransparente, primele două cifre din `#AARRGGBB` indică opacitatea.

## Paletă

Valorile sunt RGB hexazecimal. În fișierele `.vstheme`, prefixul `FF` reprezintă opacitatea completă.

| Rol | Light | Dark |
| --- | --- | --- |
| Fundal principal al dialogului | `#F4F1FB` | `#211B30` |
| Text principal | `#271938` | `#F5F1FF` |
| Fundal arbore | `#FDFBFF` | `#181426` |
| Câmp de editare | `#FFFFFF` | `#2A233D` |
| Contur câmp activ | `#7032BE` | `#58E6F3` |
| Fundal selecție activă | `#E3D7FF` | `#503377` |
| Text selecție activă | `#301559` | `#FFFFFF` |
| Buton apăsat | `#6732B8` | `#663AB5` |
| Contur pictogramă | `#240F34` | `#FFF7FF` |
| Accent pictogramă | `#7C20D5` | `#36EBF3` |
| Avertisment în pictogramă | `#9B4F00` | `#FFC067` |
| Eroare în pictogramă | `#AC224A` | `#FF829F` |

Contrastul calculat din culorile opace ale textului și fundalului dialogului este 14,68∶1 în Light și 14,96∶1 în Dark. Pe selecția activă este 11,20∶1 și respectiv 10,09∶1. Aceste măsurători acoperă perechile specificate. Controalele native, antialiasingul, elementele dezactivate și temele personalizate necesită inspecție vizuală separată.

## Pictograme și stări

Cele 62 de simboluri au perechi cu nume identice în [Light](mRemoteNG/Resources/Light) și [Dark](mRemoteNG/Resources/Dark). Resursele universale din [Resources](mRemoteNG/Resources) rămân disponibile pentru contrast ridicat și pentru o variantă lipsă. La dimensiunea de bază, un simbol ocupă 16 × 16 px și are fundal transparent.

| Exemplu | Light | Dark |
| --- | --- | --- |
| Dosar nou | ![Dosar nou](mRemoteNG/Resources/Light/AddFolder_16x.png) | ![Dosar nou](mRemoteNG/Resources/Dark/AddFolder_16x.png) |
| Terminal | ![Terminal](mRemoteNG/Resources/Light/Console_16x.png) | ![Terminal](mRemoteNG/Resources/Dark/Console_16x.png) |
| Căutare | ![Căutare](mRemoteNG/Resources/Light/Search_16x.png) | ![Căutare](mRemoteNG/Resources/Dark/Search_16x.png) |
| Configurare | ![Configurare](mRemoteNG/Resources/Light/Settings_16x.png) | ![Configurare](mRemoteNG/Resources/Dark/Settings_16x.png) |

| Semn | Semnificație |
| --- | --- |
| ![Bifă](mRemoteNG/Resources/HostStatus_On.png) Bifă în cerc | Gazdă accesibilă |
| ![Cruce](mRemoteNG/Resources/HostStatus_Off.png) Cruce în octogon | Gazdă inaccesibilă |
| ![Semn de întrebare](mRemoteNG/Resources/HostStatus_Check.png) Semn de întrebare în romb | Stare necunoscută |
| Fără marcaj de gazdă | Monitorizare dezactivată |
| ![Triunghi](mRemoteNG/Resources/ConnectedOverlay.png) Triunghi | Sesiune activă, independent de accesibilitatea gazdei |

Pentru avertismente folosim un triunghi cu semn de exclamare, iar pentru erori un octogon cu o cruce. Pictogramele dispozitivelor, mărcile furnizorilor, pictogramele personalizate și monograma aplicației își păstrează identitatea în ambele teme. Numele fișierelor din [Icons](mRemoteNG/Icons) sunt referințe folosite de profiluri.

## Pagina About

[About](mRemoteNG/UI/Forms/FrmAbout.cs) folosește aceeași monogramă mR și aceeași funcție de desenare ca ecranul de pornire. Antetul păstrează proporțiile fibrelor și afișează versiunea curentă. Informațiile despre compilare și linkurile preiau culorile temei active. Pagina citește versiunea .NET din proces, versiunea PuTTY din executabil și numărul tipurilor de conexiune din `ProtocolType`. Versiunea .NET poate diferi de cea din [inventarul pachetelor](docs/DEPENDENCIES.md) când aplicația folosește runtime-ul instalat în Windows.

Secțiunile dedicate forkului și proiectului original se așază una sub alta când lățimea sau fontul o cer. Verifică în ambele teme accesul din tastatură la linkurile din partea de jos, inclusiv la 800 × 600 și 24 pt.

## Pornire și distribuție

[Fundalul](mRemoteNG/Resources/OpticalGlass.png) de 2172 × 724 px conține monograma, fără textul versiunii. La 96 DPI, [formularul de pornire](mRemoteNG/UI/Forms/FrmSplashScreenNew.cs) folosește un cadru de 900 × 240 px. Imaginea se scalează proporțional, cu decupare simetrică sus și jos. Titlul folosește Segoe UI Semibold la 65 px, ediția și versiunea folosesc Segoe UI la 23 px. Coordonatele se scalează împreună cu cadrul și se limitează la zona de lucru.

| Scalare Windows | Dimensiune când există spațiu |
| --- | --- |
| 100% | 900 × 240 px |
| 125% | 1125 × 300 px |
| 150% | 1350 × 360 px |
| 200% | 1800 × 480 px |

Monograma simplificată se folosește pentru [executabil](mRemoteNG/Icons/mRemoteNG.ico), bara de activități și [instalator](mRemoteNGInstaller/Installer/Resources). Pictograma ICO include cadre de 16, 20, 24, 32, 40, 48, 64, 96, 128 și 256 px. Panourile instalatorului păstrează zone libere pentru text. [Indicatorul de încărcare](mRemoteNG/Resources/Loading_Spinner.gif) are 12 cadre.

## Implementare și întreținere

1. Editează paletele [Light](mRemoteNG/Themes/Optical%20Glass%202027%20Light.vstheme) și [Dark](mRemoteNG/Themes/Optical%20Glass%202027%20Dark.vstheme) în pereche. Păstrează numele salvate în profiluri. [OsAppTheme](mRemoteNG/Themes/OsAppTheme.cs) alege varianta Windows și clasifică luminozitatea temei active.
2. Pentru o comandă nouă, adaugă resursa universală și două fișiere PNG cu același nume terminat în `_16x.png`. Proiectul încorporează automat perechile. Verifică după regenerarea [resurselor](mRemoteNG/Properties/Resources.Designer.cs) că managerul utilizat rămâne [ThemeResourceManager](mRemoteNG/Themes/ThemeResourceManager.cs).
3. [ThemeManager](mRemoteNG/Themes/ThemeManager.cs) actualizează pictogramele înainte de a notifica ferestrele. Controalele care păstrează un bitmap îl primesc actualizat în același obiect. Listele native, copiile scalate și pictogramele ferestrelor trebuie reîmprospătate separat. Nu elibera o resursă comună dintr-un control.
4. Verifică un profil nou cu Windows luminos și întunecat, o temă manuală veche și revenirea la sincronizare. Compară același panou în secvența Dark → Light → Dark, fără repornire. Controlează selecția, focusul, pictogramele de stare, textele lungi și butonul Apply la 800 × 600.
5. [Testele de propagare](mRemoteNGTests/Themes/LiveThemePropagationTests.cs) verifică pictogramele existente. [Scenariul Windows](mRemoteNGSpecs/Fixtures/ThemeSwitchAcceptanceTests.cs) inspectează pixelii din panoul de opțiuni. [Verificarea de aspect](mRemoteNGSpecs/Fixtures/VisualLayoutAuditAcceptanceTests.cs) acoperă dimensiuni diferite de fereastră și font.
