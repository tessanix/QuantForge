# QuantForge

Plateforme locale de recherche en .NET 10 et C# 14 : stratégies ORB et Ichimoku, simulations synthétiques et rejeux historiques exploratoires. L'application peut lire des données de marché, mais ne connecte aucun compte de courtage et n'envoie aucun ordre réel. Les données, hypothèses et limites de chaque expérience sont documentées séparément.

[Documentation](docs/README.md) · [Reprise](docs/reprise.md) · [Pilotage](docs/pilotage.md) · [Sprint 1](docs/sprint-01.md) · [Instructions des agents](AGENTS.md)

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

## Rejeu Ichimoku synthétique

La commande « dotnet run --project src/QuantForge.Console -- ichimoku-replay configs/ichimoku-synthetic.json <minutes.json> » produit un rapport JSON. Chaque minute doit fournir le calendrier et la séance précédente sous la forme IchimokuReplayMinute. Voir docs/strategies-julia-10.md et le suivi de la vague 10. Les coûts de cette configuration sont hypothétiques.

## CSV ES et échéances explicites

La commande suivante prend un CSV limité exactement aux séances fournies, un calendrier de séances et un manifeste d’échéances. Elle suppose les dates du CSV en UTC au début de la minute. Le calendrier et le manifeste doivent provenir de sources contrôlées indépendamment.

    dotnet run --project src/QuantForge.Console -- ichimoku-csv configs/ichimoku-synthetic.json <es.csv> <seances.json> <echeances.json>

Les séances JSON portent openUtc, closeUtc et liquidationBarStartUtc, en UTC, fin exclue. Les segments portent contractId, startUtc, endUtc et knownAtUtc, en UTC. Les segments sont contigus, connus au plus tard au début et couvrent les minutes. Au moins deux séances complètes sont exigées. Une minute manquante ou hors calendrier interrompt le rejeu. La disponibilité est supposée à la fin de chaque minute.

Les commandes Ichimoku à fichiers acceptent en fin d'arguments `--manifest <nouveau-fichier.json>`. Le manifeste enregistre les empreintes des fichiers identifiés, des binaires chargés et des octets de sortie, ainsi que le mode et le runtime. Il refuse d'écraser un fichier existant. Il ne capture pas automatiquement l'identité Git ni le protocole et ne prouve ni l'authenticité des données ni l'absence de modification transitoire ; compléter ces informations pour une expérience reproductible.

Les expériences ORB `simulate`, `backtest`, `replay-march-2023`, `replay-2023`, `study-2023` et `compare-2023` acceptent en fin d'arguments `--manifest <nouveau-fichier.json> --protocol <protocole.md>`. Ce suffixe est aussi utilisable pour les commandes Ichimoku à fichiers. Il ajoute le protocole explicite et une identité des sources locales, y compris les fichiers non suivis, aux empreintes des binaires et des entrées. L'inventaire couvre les fichiers source et de construction pris en charge ; il ne prouve pas que les binaires ont été compilés depuis ces sources. L'ancien suffixe Ichimoku sans protocole reste disponible pour compatibilité.

Exécuter ces commandes depuis la racine du dépôt. L'identité recense sous `src/` les fichiers `.cs`, `.csproj`, `.props`, `.targets` et `.resx`, ainsi que les fichiers de construction racine reconnus ; elle ne recense pas les tests, scripts ou autres documents. Les chemins absolus figurent dans le manifeste : le conserver localement et éviter d'y référencer des secrets. Les contrôles avant et après calcul ne garantissent pas l'absence d'une modification transitoire.

L'empreinte du rapport correspond aux octets UTF-8 émis sur la sortie standard. Une redirection PowerShell peut les transcoder ou ajouter une marque UTF-8 : comparer alors les octets capturés directement plutôt que supposer que le fichier redirigé est identique.

Une séance peut préciser breaks, tableau optionnel de pauses internes avec startUtc et endUtc en UTC, début inclus et fin exclue. Chaque pause doit être strictement à l’intérieur de la séance ; une barre pendant la pause ou une liquidation prévue durant celle-ci est refusée. La séance reste entière pour le calcul de la séance précédente. Les pauses doivent provenir d’un calendrier vérifié et ne doivent pas servir à masquer des minutes manquantes.

Le format commun de bougies v1 est décrit dans [format-donnees-backtest.md](docs/format-donnees-backtest.md). Pour un CSV v1 contenant les bougies ES d’un rejeu avec séances et échéances explicites, la commande `ichimoku-csv-v1` accepte les mêmes arguments que `ichimoku-csv`. Elle ne vérifie pas encore automatiquement le manifeste de provenance. Le calendrier strict exige actuellement une disponibilité égale à la clôture de minute, même si le format v1 sait représenter une disponibilité plus tardive. Les autres stratégies conservent leurs formats et adaptateurs existants.

Pour les données ES Databento, les commandes supplémentaires ont des portées distinctes :

| Commande | Contrôle | Limite principale |
| --- | --- | --- |
| `verify-es-provenance` | Bougies, échéances et manifestes locaux | Ne vérifie pas le contenu du flux de statuts |
| `ichimoku-csv-v1-provenance` | Provenance et statuts dans le rejeu diagnostique | Refuse les interruptions imprévues |
| `ichimoku-csv-v1-resolved` | Autorise une interruption résolue à plat sous conditions | Refuse tout engagement actif |
| `ichimoku-csv-v1-equal-events` | Variante pour certaines heures d'événement égales | Définie après observation ; refuse tout engagement actif |

Voir [format des données](docs/format-donnees-backtest.md), [suivi des interruptions](docs/suivi-interruptions-resolues.md) et [variante des heures égales](docs/variante-statuts-horloge-egale.md). Ces contrôles ne prouvent ni l'exhaustivité des flux ni les fills MES, et aucun backtest reconstruit complet n'est validé. La syntaxe complète apparaît dans l'aide de la console.

Une variante diagnostique distincte est décrite dans [suivi-variante-seances-lacunes.md](docs/suivi-variante-seances-lacunes.md). La commande `ichimoku-csv-v1-diagnostic <options.json> <fichier.csv> <séances.json> <échéances.json> <répertoire-status> <manifeste-status.json> AssumedCompleteSourceNoTrades` exige des horaires déclarés connus avant chaque séance, une hypothèse explicite de complétude, des statuts et leur manifeste. Ces éléments ne prouvent pas automatiquement l’authenticité ou la complétude du flux ; le rejeu strict reste la référence par défaut.

Le manifeste ne prouve pas l’échéance du fichier, ni son absence d’ajustement. À chaque changement, les indicateurs sont réinitialisés et la séance précédente issue de l’ancien contrat est écartée. Si une position ou un ordre existe, le rejeu s’arrête. Aucune opération de roulement ni coût de double exécution n’est simulé. Le nouvel échéancier doit être renseigné depuis les données et le calendrier vérifiés, pas déduit du symbole ES.

## Rejeu ES exploratoire, échéance inconnue

    dotnet run --project src/QuantForge.Console -- ichimoku-csv-observed configs/ichimoku-synthetic.json data/ES-2021-2023.csv

Cette commande regroupe les bougies observées à 22 h UTC, marque chaque lacune et applique une convention intraminute exploratoire. La série ne précise pas les échéances. Le rapport et ses limites sont documentés dans docs/sprint-01.md. Utiliser uniquement des données autorisées, les coûts fournis sont fictifs.

La comparaison des frais, glissements et ambiguïtés de ce rejeu est documentée dans docs/sensibilite-ichimoku-2021-2023.md. Le champ facultatif stressAmbiguity active le scénario contrefactuel intraminute lors d’un rejeu exploratoire.

## Risque Ichimoku exploratoire

Les limites optionnelles en USD et fraction de drawdown sont décrites dans docs/risque-ichimoku-2021-2023.md. Le scénario configs/ichimoku-risk-study.json illustre 22 USD par jour, 44 USD par semaine et 5 % de drawdown au même capital fictif que le témoin. Il utilise les clôtures de minute reçues. Ces seuils ne garantissent pas la perte maximale.

## Comparaison ES avec Databento

La demande de coût gratuite et le comparateur OHLCV sont décrits dans docs/comparaison-databento-es.md. Le CSV Databento doit être un export en points avec symbole et horodatages UTC lisibles. Vérifier les droits et le coût du compte avant le téléchargement.

## Recherche ORB à fréquence hebdomadaire

Le [protocole figé](docs/proposition-recherche-orb-hebdomadaire.md) compare une variante autorisant les entrées le premier jour de séance de chaque semaine aux témoins ORB quotidien et cash. Le plafond reste de trois candidats : il s’agit d’une séance active au plus par semaine, pas nécessairement d’une seule transaction. Le fichier `configs/backtest-2023-weekly.json` active `firstSessionOfWeekOnly` ; les autres règles et coûts du témoin sont conservés.

Empreinte SHA-256 du protocole : `F95A15BDE202DE2A13DCB125B7600DA49C208D1CB4023581968B1D29C9EE963F`. Le [rejeu exploratoire 2023](docs/resultats-orb-frequence-2023.md) donne -75,340016 USD pour le quotidien, -37,835128 USD pour l’hebdomadaire et 0 USD pour cash, sous les frais simulés ; les 236 séances du témoin sont identiques au rapport existant. L’univers a été choisi rétrospectivement, 2023 est déjà exposée à la recherche et ces résultats ne constituent pas une validation prospective ; 2026 reste réservée.

## Étudier le verrou de drawdown

Les simulations ORB et le rejeu futures Ichimoku acceptent `drawdownLimitEnabled` dans leurs options de risque : `true` par défaut, `false` pour désactiver uniquement le verrou persistant de drawdown. Les plafonds journaliers et hebdomadaires, les contraintes de position et les sorties de protection restent actifs ; un seuil `drawdownFraction` valide reste requis. Pour ORB, [cette configuration de recherche](configs/backtest-2023-no-drawdown.json) reprend le témoin 2023 avec ce seul verrou désactivé. Comparer à configuration et données identiques, en conservant rapport et manifeste. Un tel scénario peut subir des pertes et un drawdown plus importants.

Dans le rejeu Ichimoku, placer le champ dans `riskLimits` ; `riskLimits: null` est un cas différent qui désactive aussi les limites journalière et hebdomadaire. Le broker ICT préparatoire est décrit dans [la fiche ICT](docs/preparation-ict-causal.md) ; son raccordement au rejeu historique reste à finaliser.
## Pilote ICT sur ESH3

La commande `ict-replay` lit une configuration, des bougies normalisées, un calendrier, le manifeste de partition, un manifeste de statuts et leur répertoire. Elle contrôle rétrospectivement les statuts sous hypothèse de couverture, puis traite les séances sans fabriquer de bougies. Le calendrier reste hypothétique et les résultats sont exploratoires. Les hypothèses figées et les bornes du pilote figurent dans [le protocole ICT](docs/protocole-ict-causal-v1.md) ; les résultats et leurs limites dans [le bilan](docs/resultats-ict-pilote-esh3.md).

```powershell
dotnet run --project src/QuantForge.Console -- ict-replay configs/ict-pilot-drawdown-on.json data/normalise/databento/GLBX.MDP3/ESH3/ohlcv-1m.csv configs/ict-esh3-pilot-sessions.json data/normalise/databento/GLBX.MDP3/ESH3/manifest.json data/databento-status-evidence-v1.json data/databento-status-2021-2023 --manifest results/ict-nouveau-manifeste.json --protocol docs/protocole-ict-causal-v1.md
```

Le manifeste doit désigner un fichier encore inexistant. Il capture les entrées, la configuration, les sources et les assemblages ; conserver aussi la sortie JSON. La variante sans verrou utilise `configs/ict-pilot-drawdown-off.json` et un autre manifeste. Un rapport `complete=false` est un préfixe interrompu, pas une performance complète. En cas de refus avant démarrage du moteur, la console renvoie une erreur sans rapport.
La commande ICT accepte aussi `ESM3` comme dernier argument avant les options de manifeste. Chaque échéance requiert sa propre partition, son manifeste et son fichier de statut ; la commande vérifie leur identité. Les comptes des pilotes ESH3 et ESM3 sont initialisés séparément, sans roulement simulé. Le protocole et les résultats du second bloc figurent dans [le bilan ESM3](docs/resultats-ict-esm3-risque55-v1.md).