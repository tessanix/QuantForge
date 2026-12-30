# QuantForge

Application console de recherche ORB en .NET 10 et C# 14. Aucun accès courtier ni ordre réel. Backtest multi-séances disponible sur historique synthétique.

[Pilotage](docs/pilotage.md) · [Sprint 1](docs/sprint-01.md) · [Instructions des agents](AGENTS.md)

## Démarrage

Depuis la racine du dépôt avec le SDK 10 de préférence (global.json autorise un SDK supérieur en repli, runtime 10 requis), exécuter

```powershell
dotnet build QuantForge.slnx
dotnet test QuantForge.slnx
dotnet run --project src/QuantForge.Console -- validate configs/orb-v1.json
dotnet run --project src/QuantForge.Console -- size configs/orb-v1.json configs/sizing-example.json
```

Le code retour vaut 0 en cas de succès, 1 pour un fichier invalide ou inaccessible et 2 pour une commande incorrecte. Les paramètres JSON couvrent une partie du [protocole ORB](docs/comparaison-orb.md).

## Dimensionnement simulé

Le scénario fictif donne 5 actions de 100 USD, stop théorique à 99,70 USD, frais estimés à 0,90 USD et risque prévu de 2,40 USD. Le résultat zéro action signifie que le budget ne permet aucune entrée.

Les montants sont en decimal. Le taux usdPerEur indique le nombre de dollars par euro. Le cash disponible exclut les réservations. Le risque engagé inclut les ordres en attente. Le calcul réserve les coûts aller-retour en totalité et arrondit la quantité à l'entier inférieur sous les trois plafonds de montant, de cash et de risque. Les coûts sont hypothétiques et combinent un montant fixe et des points de base du nominal. Le scénario doit préciser tickSizeUsd. Le stop vendeur est arrondi vers le bas avant dimensionnement. Le modèle ne simule ni tarification complète ni saut de prix. Le stop ne garantit aucune perte maximale.

## Architecture

Directory.Build.props centralise la cible et la version du langage. Le cœur ne dépend ni de LEAN ni de la console. La console assure la lecture JSON stricte et la présentation des résultats. Les tests xUnit vérifient en particulier les limites de budget et les refus.

La sonde tests/LeanProbe cible également net10.0 et reste hors solution. Elle teste le chargement du type QCAlgorithm et une moyenne mobile de deux valeurs. Avant toute intégration, réexaminer les alertes sur [DotNetZip 1.16.0](https://github.com/advisories/GHSA-xhg6-9j5j-w4vf) et [System.Drawing.Common 4.7.0](https://github.com/advisories/GHSA-rxg9-xrhp-64gj) de la version QuantConnect.Algorithm 2.5.17554.


## Rejouer une séance fictive

Depuis la racine du dépôt en PowerShell

```powershell
dotnet run --project src/QuantForge.Console -- simulate configs/orb-v1.json configs/session-demo.json
```

Le JSON renvoyé contient les événements UTC, les transactions closes et le rapprochement du compte en USD. Le scénario du 10 mars 2026 utilise 2 200 USD, équivalent fictif de 2 000 EUR au taux de 1,10. Résultat de contrôle : deux opérations, +5,70 USD net et risque final nul. Aucun rendement ne peut en être déduit.

Le scénario fournit une bougie initiale par symbole et des statistiques historiques précalculées. rangeMinutes et historySessions doivent coïncider avec la configuration. Les bougies retardées sont exclues au classement, les égalités départagées par symbole. Une tentative par titre, au premier prix observé au moins un pas au-dessus du haut. Les prix après ouverture sont ordonnés par secondsFromOpen puis par ordre du fichier. La fenêtre de 55 minutes exclut sa borne finale. La liquidation requiert un prix dans les cinq dernières minutes avant la clôture. Sans prix le scénario échoue.

Ce rejeu local sur événements synthétiques suppose une exécution intégrale au prix observé avec coûts aller-retour réservés à l’entrée. Les produits des ventes restent indisponibles. Le calendrier hors week-end, les jours fériés et les séances écourtées sont à renseigner dans les scénarios. Aucun flux réel, courtier ou moteur LEAN ne participe à ce test.

## Backtest synthétique multi-séances

```powershell
dotnet run --project src/QuantForge.Console -- backtest configs/orb-v1.json configs/backtest-demo.json configs/history-demo.csv
```

[Format et limites](docs/historique-synthetique.md). Cette commande écrit le rapport JSON sur la sortie standard. Le dossier results est ignoré par Git. Utiliser une redirection pour conserver un nouveau rapport.
## Architecture de la vague 4

- QuantForge.Core porte les règles, les indicateurs et les contrôles de risque.
- QuantForge.Infrastructure traduit le CSV de démonstration et fournit ses horaires.
- QuantForge.Backtesting orchestre les séances, le courtier simulé et les rapports.
- QuantForge.Console relie les composants. La [sonde LEAN](docs/lean-proof.md) reste indépendante.

## Préparer un échantillon de données minute

La commande suivante lit deux variables d’environnement locales ALPACA_API_KEY et ALPACA_API_SECRET. Elle interroge uniquement l’API de données et écrit les barres brutes sur la sortie standard. Utiliser un compte autorisé, sans partager les secrets. Le dossier data est ignoré par Git.

    New-Item -ItemType Directory -Force data | Out-Null
    dotnet run --project src/QuantForge.Console -- fetch-bars AAPL 2022-01-03T14:30:00Z 2022-01-03T14:35:00Z > data/aapl-sample.json

Le début est inclus et la fin exclue. La requête utilise SIP, les prix bruts et asof=-. Elle suit les pages et demande des horaires avec décalage explicite. La sortie n’est pas automatiquement contrôlée par HistoricalMinuteBarValidator. Les barres finales n’établissent pas leur disponibilité en temps réel. Consulter docs/protocole-alpaca.md avant toute utilisation pour un backtest.

## Vague 6 — pilote AAPL de mars 2023

Depuis la racine du dépôt, dans PowerShell 7.1 ou supérieur, exécuter `pwsh -File .\Replay-March2023.ps1`. Utiliser les deux clés Paper aux invites masquées, jamais dans la ligne de commande. Le script appelle seulement le service de données et restaure les variables après téléchargement. Vérifier les droits de conservation locale du compte. Relancer avec `-Offline` pour contrôler l’empreinte SHA-256 et rejouer le fichier sans nouvelle requête Alpaca. Les données et leur manifeste restent dans data, le rapport dans results/AAPL-202303.json. Chaque rejeu réussi remplace ce rapport.

Le calendrier fixe de [mars 2023](https://ir.theice.com/press/news-details/2021/NYSE-Group-Announces-2022-2023-and-2024-Holiday-and-Early-Closings-Calendar/default.aspx) couvre 23 séances de 9 h 30 à 16 h à New York. Une minute manquante, dupliquée ou invalide bloque le rejeu. Les horaires étendus sont exclus. Les 14 premières séances alimentent les indicateurs, les 9 suivantes servent au test. Les extrêmes et la clôture de la séance entière ne mettent à jour les indicateurs qu’après la séance.

La plage initiale couvre cinq minutes. Le modèle suppose la bougie complète disponible à sa fin et son premier échange observable dès le début, indépendamment de la publication finale. Les observations après la plage commencent à 9 h 36 et sont arrondies au cent. Les franchissements intraminute peuvent être manqués. Les exécutions simulées ignorent le carnet, la latence réelle et les corrections tardives. Les fonds sont réutilisables dès la séance suivante par hypothèse. Les coûts aller-retour de configs/backtest-demo.json sont de 0,70 USD plus 4 points de base, pour un capital simulé de 2 200 USD. Ce pilote mono-action vérifie le fonctionnement technique. Le protocole de recherche multi-titres reste à réaliser.

Pour un fichier local au format fetch-bars, utiliser `dotnet run --project src/QuantForge.Console -- replay-march-2023 configs/orb-v1.json configs/backtest-demo.json AAPL data/AAPL-202303-sip.json`. Cette commande directe suppose que le symbole fourni correspond au fichier, sans vérifier le manifeste.

Les rapports JSON sont indentés. Les fichiers de bougies restent des tableaux JSON avec une bougie par ligne. Le manifeste contrôle les octets du fichier, y compris les fins de ligne. Pour le premier fichier converti, originalSha256 conserve aussi l’empreinte avant mise en forme.

## Vague 7 — dix actions américaines en 2023

Depuis la racine du dépôt sous PowerShell 7.1 ou supérieur, télécharger une fois puis rejouer localement.

```powershell
pwsh -File .\Fetch-2023.ps1
pwsh -File .\Fetch-2023.ps1 -Offline
pwsh -File .\Replay-2023.ps1
```

Le [cache mensuel](docs/data-07.md) vérifie les empreintes et les paramètres des lots. Les clés Paper restent aux invites du téléchargement. Le rejeu lit configs/universe-2023.json et configs/backtest-2023.json. Les paramètres facultatifs -Universe et -Options permettent de choisir d’autres fichiers. Utiliser -Name pour distinguer les essais, le rapport de même nom est remplacé après réussite. Le rapport par défaut est results/orb-2023.json. La commande directe est `dotnet run --project src/QuantForge.Console -- replay-2023 configs/orb-v1.json configs/backtest-2023.json configs/universe-2023.json data/2023`.

Le portefeuille est partagé entre les titres. Le moteur exige toutes les minutes régulières pour chaque titre. Une lacune bloque le rejeu, sans interpolation. Janvier commence par 14 séances d’initialisation. Le [calendrier 2023](https://ir.theice.com/press/news-details/2021/NYSE-Group-Announces-2022-2023-and-2024-Holiday-and-Early-Closings-Calendar/default.aspx) comprend 250 séances, dont le 3 juillet et le 24 novembre à clôture anticipée. Le règlement simulé des ventes suit [T+2](https://www.sec.gov/newsroom/press-releases/2017-68-0), avec exclusion du [9 octobre](https://www.dtcc.com/-/media/Files/pdf/2023/9/13/a9338.pdf) du décompte. Les fonds non réglés restent inclus dans la valeur du compte. Le pilote de mars conserve son ancienne convention.

Les [motifs de décision](docs/decisions-07.md) permettent d’auditer le classement. Les [hypothèses d’exécution](docs/execution-07.md) utilisent les observations brutes au signal, un pas de 0,01 USD aux exécutions, 0,70 USD et 4 points de base aller-retour sur le notionnel d’entrée. Le glissement supplémentaire est nul par défaut. Un arrêt pour drawdown reste actif jusqu’à la fin du rejeu. Le drawdown du rapport est calculé aux clôtures, le contrôle du risque opère aussi en séance.

Univers fixe de grandes valeurs technologiques sélectionné rétrospectivement. Prix bruts, aucun traitement automatique des opérations sur titres ou des changements de symbole. Les résultats servent à contrôler le système, avec biais de sélection et de survivance. Ne pas étendre le calendrier ni la convention de règlement à d’autres années sans les vérifier.

En cas de suspension, le champ risk du journal indique la valeur du compte, le plus haut constaté et la baisse relative au moment de la décision. Le fichier results/orb-2023.manifest.json consigne les empreintes des configurations, des manifestes mensuels, des bibliothèques et du rapport.

## Vague 8 — comparaison ORB sur le cache 2023

Depuis la racine du dépôt, ces commandes utilisent uniquement l’historique local. Les dépendances .NET doivent être disponibles.

```powershell
pwsh -File .\Study-2023.ps1
pwsh -File .\Measure-Costs.ps1 -Report results/orb-2023.json -OutputPath results/costs-2023.json
dotnet run --project integrations/ShortStudy
```

Ouvrir results/study-2023.html dans un navigateur. Le rapport est autonome et ne requiert aucun serveur. Le sélecteur affiche les courbes de capital et de baisse aux clôtures, les résultats mensuels et le tableau des 35 scénarios. Le fichier results/study-2023.json conserve leurs paramètres, métriques et résultats quotidiens. La commande de coûts utilise le rapport de référence de la vague 7. Le programme indépendant ShortStudy produit results/short-2023.json sans modifier le portefeuille acheteur.

Consulter [le protocole](docs/protocole-08.md), [les hypothèses de sortie](docs/exits-08.md), [les coûts](docs/costs-08.md) et [l’étude vendeuse](docs/short-08.md). Pour un rejeu détaillé d'un scénario, sauvegarder ses champs scenario.strategy et scenario.options dans deux fichiers séparés puis appeler la commande replay-2023 avec ces fichiers et le même univers. Les paramètres facultatifs triggerTicks, exitMode et stopFill valent respectivement 1, Close et MinuteLow par défaut.

Tests complémentaires à la solution principale avec `pwsh -File .\tests\Test-MeasureCosts.ps1` et `dotnet test integrations/ShortStudy/Tests`.

## Vague 9 — trois familles de stratégies

Depuis la racine du dépôt, sur le cache 2023 déjà vérifié, lancer les commandes suivantes.

```powershell
pwsh -File .\Compare-2023.ps1
dotnet run --project integrations/HoursStudy
dotnet test integrations/HoursStudy/Tests
```

Ouvrir results/families-2023.html pour les courbes et le tableau. Le journal complet est dans results/families-2023.json. Le rapport contient un témoin ORB (plan nul), puis un portefeuille indépendant par ligne du tableau JSON configs/strategies-2023.json. Les champs plan.strategy et plan.variant identifient la règle utilisée. Le champ report.strategy conserve les paramètres de référence partagés avec le moteur historique. Les paramètres propres au breakout et à son filtre RVOL ne s’appliquent qu’au témoin. Pour une autre sélection d’essais, fournir -Plans et -Name. Les horaires entryStart et entryEnd sont exprimés à New York au format HH:mm:ss, sur une minute entière, fin exclue. Les indicateurs commencent à 9 h 30. Les entrées s’arrêtent au plus tard cinq minutes avant la clôture.

Voir [protocole](docs/protocole-09.md), [VWAP](docs/vwap-09.md), [repli en tendance](docs/pullback-09.md) et [horaires](docs/hours-09.md). Le programme HoursStudy fonctionne séparément. Aucun ordre hors séance. Fichiers de données et rapports générés ignorés par Git.
