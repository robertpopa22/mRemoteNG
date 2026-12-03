You are right—thank you for calling that out. `#258` and `#259` are independent issues, and piggybacking the French menu/toolbar checks onto the `#259` theme-switch test coupled two unrelated scenarios.

We split the UI acceptance coverage into two separate fixtures (commit `9970f40b3`):
- `ThemeSwitchAcceptanceTests` (`#259` only, default English UI): tests only switching from the dark Windows theme to the configured light theme.
- `FrenchUiLocalizationAcceptanceTests` (`#258` only, `OverrideUICulture = "fr"`, no theme change step): launches directly in French and checks the top-level menu bar, dropdown items (`Connexions récentes`, `Session suivante`, `Connexions actives`, `Testeur de connexion`, `Raccourcis clavier...`), `Connexion rapide`, `Rechercher`, `Groupes intelligents`, and the translated `Fichier -> Options...` pages (`Démarrer/Quitter`, `Apparence`, `Connexions`, `Onglets & panneaux`, `Sécurité`, `Avancé`, `Sauvegarde`, `Configuration`) at startup.

Both standalone UI runs passed in the isolated Windows lab. No `#258` translation code changed after `e3928d9`, so both build 3814 (`fe7d384`) and the current [3 December x64 nightly, build 3816 (`46ef2b1`)](https://github.com/robertpopa22/mRemoteNG/releases/tag/nightly) include all `#258` French menu/toolbar fixes whenever you have a chance to check them on your `fr-FR` setup.

If this project helps you, please star it: https://github.com/robertpopa22/mRemoteNG
Qodo's free open-source plan requires at least 200 stars on this repository (or on another public repository in the same GitHub organization). Other tools we use ask for more. A star is what keeps those tools available.
