# Commandes et outils de QuantForge

Exécuter depuis la racine du dépôt avec .NET 10. Les scripts d’étude utilisent PowerShell 7.1 ou ultérieur. Les chemins ci-dessous sont relatifs à la racine. Conserver les anciens résultats. Choisir un nom neuf à chaque publication.

## Où ranger les fichiers

Les chemins des plans sont relatifs à la racine contenant `QuantForge.slnx`. Utiliser `/` et conserver la casse, y compris les identifiants fournisseur. Les dossiers métier utilisent des noms anglais explicites en camelCase. Les nouveaux fichiers de configuration emploient des minuscules séparées par des tirets. La propriété `stage` précise la nature de l’expérience, même lorsqu’un profil porte un nom historique.

| Dossier | Usage |
|---|---|
| `configs/examples/` | Exemples autonomes, dont la campagne et les petites grilles ORB |
| `configs/<stratégie>/experimentDefinitions/` | Définitions individuelles, par exemple [ICT ESH3](../../configs/ict/experimentDefinitions/experiment-ict-esh3.json) |
| `configs/<stratégie>/parameterGrids/` | Plans d’exploration, dont la [grille ICT](../../configs/ict/parameterGrids/ict-grid-long.json). Un plan décrit toutes les combinaisons |
| `configs/<stratégie>/strategyProfiles/` | Réglages, budgets et coûts avec leurs unités |
| `configs/ict/tradingSessions/`, `configs/orb/study2023/` | Séances retenues par les protocoles ICT et entrées communes des études ORB 2023 |
| `data/raw/` | Livraisons par source, flux et période. Garder les paires mensuelles Alpaca ensemble. Les échantillons Databento vont dans `raw/databento/GLBX.MDP3/samples/`, la série ES indépendante dans `raw/local/` |
| `data/normalized/` | Partitions Databento par jeu, période et contrat, avec `ohlcv-1m.csv` et `manifest.json` côte à côte |
| `data/tradingCalendars/`, `data/manifests/` | Calendriers candidats, justificatifs de statut, lacunes, correspondances et devis. Un calendrier candidat reste une hypothèse |
| `tools/acquisition/`, `tools/studies/`, `tools/sharedScripts/` | Acquisition, études et fonctions PowerShell partagées |
| `tools/benchmarks/` | Mesures de performance du stockage et de l’exploration |
| `tools/local/` | Scripts privés en attente de revue des dépendances et des chemins, exclus de Git. Ne pas les exécuter en l’état |

Les données de marché et les résultats restent locaux. Conserver les séries brutes et identifier chaque nouvelle livraison sans écraser la précédente. Les sorties de recherche vont dans `results/`. Après un déplacement, conserver les manifestes originaux et démarrer une campagne dans une nouvelle destination si les empreintes des plans ou des binaires ont changé.

## Parcours courant

```powershell
dotnet build QuantForge.slnx -m:1
dotnet test QuantForge.slnx -m:1 --no-build
$qf = 'src/QuantForge.Console/bin/Debug/net10.0/QuantForge.Console.dll'
dotnet $qf experiment-run configs/examples/orb/experiment-session.json
dotnet $qf explore configs/examples/orb/grid-constraints-demo.json --count
```

Utiliser le préfixe `dotnet $qf` suivi des arguments de la table. Le [README](../../README.md) fournit le même parcours avec `dotnet run`. Le [guide des campagnes](campagnes.md) décrit les 14 modes d’expérience, les plans, les options et les conditions du rejeu. Les crochets indiquent un argument facultatif.

| Arguments | Opération |
|---|---|
| `validate <orb.json>` | Vérification de la configuration ORB |
| `size <orb.json> <scénario.json>` | Dimensionnement théorique d’une position |
| `experiment-run <définition.json> [--manifest <neuf.json>]` | Essai individuel. Utiliser une définition avec le mode ORB Session ou Backtest à la place des anciens verbes simulate et backtest |
| `campaign-run <plan.jsonl> <dossier>` | Liste d’expériences. Chaque ligne doit indiquer un identifiant et une définition |
| `explore <plan.json> --count` | Décompte sans exécution. Employer cette forme seule |
| `explore <plan.json> <dossier> [options]` | Grille. Voir [parallélisme et reprise](campagnes.md#parallélisme-et-reprise) |
| `campaign-read <dossier> [stratégie]` | Flux JSONL. Contrôler le code de sortie et les avertissements avant exploitation |
| `campaign-detail <dossier> <numéro>` | Justificatif. Le numéro commence à 1 |
| `campaign-replay <dossier> <numéro> <nouveau-dossier>` | Rejeu Full d’un candidat de grille à entrées et versions identiques |
| `campaign-import <source> <dossier> [nature]` | Import de paires JSON et manifeste natif. Lire les [règles de classification](campagnes.md#importer-des-observations-antérieures) |
| `fetch-bars <symbole> <début> <fin-exclusive>` | [Alpaca](../donnees/sources-marche.md). Accès réseau et clés nécessaires, horodatages avec décalage explicite |
| `compare-es-data <local.csv> <databento.csv> <contrat> <début-Z> <fin-exclusive-Z>` | [Comparaison de deux sources](../donnees/comparaison-databento-es.md) en UTC. Lire les écarts dans le résultat |
| `verify-es-provenance <bougies> <séances> <échéances> <manifeste-status> <normalisé> <brut>` | [Cohérence locale des partitions](format-donnees-backtest.md). Ce contrôle ne lit pas le contenu du flux des statuts |

## Vérifications complémentaires hors solution

```powershell
dotnet test integrations/HoursStudy/Tests -m:1
dotnet test integrations/ShortStudy/Tests -m:1
pwsh -NoProfile -File tests/Test-MeasureCosts.ps1
pwsh -NoProfile -File tests/Test-StudyOutputs.ps1
```

La dernière commande suppose une compilation Debug. Les contrôles PowerShell utilisent des fichiers temporaires et des observations fictives.

Pour les outils C# autonomes, utiliser `dotnet run --file tools/benchmarks/<nom>.cs --artifacts-path .cli/<nom-court> -- <arguments>`. Les deux mesures ORB lancent la console Release compilée par `dotnet build QuantForge.slnx -c Release -m:1`. Éviter les chemins de compilation longs sous Windows.

| Fichier | Arguments | Finalité |
|---|---|---|
| [MeasureCampaign.cs](../../tools/benchmarks/MeasureCampaign.cs) | `<nombre> <dossier>` | Débit de stockage sur lignes fictives |
| [MeasureExploration.cs](../../tools/benchmarks/MeasureExploration.cs) | `<dossier>` | Concordance des trois niveaux de détail ORB |
| [MeasureParallel.cs](../../tools/benchmarks/MeasureParallel.cs) | `<dossier>` | Comparaison des flux ORB à différents nombres de travailleurs |

## Préparer et contrôler un lot Databento ES

Ces trois commandes hors ligne traitent les contrats trimestriels ES de GLBX.MDP3. Depuis la racine après compilation Debug, choisir une destination neuve pour chaque normalisation.

```powershell
$qf = 'src/QuantForge.Console/bin/Debug/net10.0/QuantForge.Console.dll'
$plan = 'data/manifests/databento/GLBX.MDP3/2021-2023/databento-ES-raw-2021-2023-quotes.json'
$raw = 'data/raw/databento/GLBX.MDP3/2021-2023'
$lot = 'data/normalized/databento/GLBX.MDP3/controle-01'
$calendar = 'data/tradingCalendars/cme/cme-sessions-status-candidate.json'
dotnet $qf normalize-market-data $plan $raw $lot
dotnet $qf validate-market-data $plan $raw $lot
dotnet $qf analyze-market-coverage $lot "$raw/status" $calendar
```

- `normalize-market-data` lit un tableau JSON ordonné de segments contigus, avec `symbol`, `start` inclus, `end` exclu et `estimatedUsd` facultatif. Utiliser des bornes UTC à la minute comme `2023-01-03T00:00:00Z`. Fournir un CSV par contrat dans chacun des dossiers `ohlcv-1m/` et `status/`. Le lot contient les partitions, leurs manifestes et le fichier commun `databento-status-evidence-v1.json`. Le pas ES est de 0,25 point, le volume en contrats. La disponibilité des bougies à la clôture et la complétude des statuts sont des hypothèses.
- `validate-market-data` régénère en mémoire les fichiers attendus et les compare octet par octet. Utiliser le lot complet produit ci-dessus. La collection historique conserve son manifeste de statut séparé. Le contrôle porte sur les contrats déclarés et ne certifie ni les droits ni l’authenticité des données.
- `analyze-market-coverage` écrit un diagnostic JSON sur la sortie standard. Le calendrier candidat doit référencer les mêmes contrats et empreintes de statuts. Les écarts bruts incluent les fermetures. Le taux de couverture ne compte que les minutes entières attendues. Les chevauchements et les bougies hors intervalle sont séparés. Le statut préalable se limite aux messages reçus au début de la minute ou avant. Le calendrier reconstruit reste rétrospectif. Les lacunes sont signalées sans interpolation et ne constituent pas une erreur de commande.

Vérifier le code de sortie après chaque commande. Un fichier incompatible, une chronologie invalide ou une destination de normalisation déjà occupée provoquent un refus. Ces opérations ne lancent aucune simulation.

## Scripts et études sur observations de marché

Vérifier les hypothèses des études avant de les transposer à d’autres périodes. Les contrats des études 2023 dépendent du cache local. Study et Compare recalculent le témoin avec Replay2023 et contrôlent le nombre de transactions et le net avant publication. Ce contrôle de cohérence entre parcours ne détecte pas un défaut partagé par les deux. Les scripts publient chaque fichier par renommage sans remplacement. Pour une paire, les opérations sont successives. Après interruption, conserver les pièces déjà produites, notamment une éventuelle définition personnalisée ou un fichier partiel, et choisir un nouveau nom.

| Appel depuis PowerShell | Usage et précautions |
|---|---|
| [Fetch-2023.ps1](../../tools/acquisition/Fetch-2023.ps1) avec `-VerifyOnly` | Vérifie le cache sans écriture ni réseau. `-Offline` répare les paires provisoires dans `data/raw/alpaca/sip/2023/` et signale les mois manquants sans téléchargement. Les fichiers à la racine de `data/` sont ignorés. Sans ces options, le script peut télécharger les éléments manquants. Filtres `-Symbols` et `-Months` |
| [Replay-2023.ps1](../../tools/studies/Replay-2023.ps1) avec `-Name <nom>` | Raccourci de compatibilité pour le mode Replay2023. Rapport et manifeste natif dans results/. Les paramètres personnalisés `-Universe` ou `-Options` conservent une définition à côté. Les anciens manifestes simplifiés ne sont pas convertis automatiquement |
| [Study-2023.ps1](../../tools/studies/Study-2023.ps1) avec `-Name <nom>` | Étude ORB des 35 scénarios et restitution JSON et HTML |
| [Compare-2023.ps1](../../tools/studies/Compare-2023.ps1) avec `-Name <nom> [-Plans <fichier>]` | Comparaison des familles avec témoin de référence. Utilise le même [gabarit](../study-template.html) que Study |
| [Measure-Costs.ps1](../../tools/studies/Measure-Costs.ps1) avec `-Report <rapport> [-OutputPath <neuf.json>]` | Analyse des coûts sur transactions ORB acheteuses sous les hypothèses du rapport |
| `dotnet run --project integrations/HoursStudy -- results/<neuf>.json` | [Étude des horaires](../../integrations/HoursStudy/Program.cs). Destination facultative, défaut hours-2023.json dans results/ |
| `dotnet run --project integrations/ShortStudy -- results/<neuf>.json` | [Étude vendeuse](../../integrations/ShortStudy/Program.cs). Destination facultative, défaut short-2023.json dans results/ |
| [Get-DatabentoQuote.ps1](../../tools/acquisition/Get-DatabentoQuote.ps1) | Exemple de devis réseau ESH3 sur une fenêtre fixe de janvier 2023. Nécessite DATABENTO_API_KEY |
| [LeanProof/Run.ps1](../../integrations/LeanProof/Run.ps1) et [LeanStopProof/Run.ps1](../../integrations/LeanStopProof/Run.ps1) | [Sondes LEAN](lean.md) avec deux scénarios distincts. Téléchargement possible des métadonnées manquantes, validation des empreintes avant publication |

Les aides [StudyOutputs.ps1](../../tools/sharedScripts/StudyOutputs.ps1) et [LeanChecks.ps1](../../integrations/LeanChecks.ps1) sont chargées par les scripts. Les utilitaires ponctuels de `tools/local/` sont privés et conservés en l’état. Leurs anciens chemins doivent être revus avant toute utilisation.
