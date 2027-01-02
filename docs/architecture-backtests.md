# Architecture des simulations

La console reçoit une commande. Application choisit un adaptateur, vérifie les entrées et prépare les justificatifs. Backtesting fait avancer la simulation selon les informations reçues. Core fournit les règles métier. Infrastructure lit les fichiers et publie le catalogue. Le [pilotage](pilotage.md) conserve les décisions et le [guide des campagnes](guides/campagnes.md) décrit les formats.

## Organisation des sources

Les cinq projets de `src/` conservent leurs dépendances et leurs espaces de noms. Les dossiers C# emploient des noms métier en PascalCase. Ils servent à retrouver une responsabilité et ne créent pas de frontière d’assemblage.

| Besoin | Où intervenir |
|---|---|
| Règles et signaux | `Core/Strategies/{Orb,Ict,Ichimoku}/`. Une stratégie d’un seul fichier peut rester dans `Strategies/`. Extraire un indicateur dans `Core/Indicators/` lorsque plusieurs stratégies partagent effectivement sa définition et sa disponibilité temporelle. |
| Simulation sur actions | `Backtesting/Equities/` pour les séances et l’historique, `Execution/` pour le courtier et les positions, `Studies/` pour les études annuelles. |
| Simulation sur futures | `Backtesting/Futures/` pour le compte et les échéances. `Ict/` et `Ichimoku/` gardent les règles propres à chaque parcours. [IchimokuFuturesExecution](../src/QuantForge.Backtesting/Futures/Ichimoku/IchimokuFuturesExecution.cs) dépend des signaux et sorties Ichimoku. |
| Essais préparés | `Backtesting/ParameterExploration/` porte les contrats et l’ordre des essais. `PreparedBacktests/` adapte les observations préparées à chaque simulation. |
| Expérience ou campagne | `Application/Experiments/` réunit [ExperimentRunner](../src/QuantForge.Application/Experiments/ExperimentRunner.cs) et [CampaignRunner](../src/QuantForge.Application/Experiments/CampaignRunner.cs). Tous deux orchestrent des expériences. La persistance des campagnes relève de `Infrastructure/Reporting/`. |
| Grilles et traitement par lots | `Application/ParameterExploration/` définit les axes et les contraintes. `BatchProcessing/` gère les lots, la mémoire et la reprise. Les variantes par stratégie sont dans `Application/Strategies/{Orb,Ict,Ichimoku}/`. |
| Données et justificatifs | `Application/MarketData/` coordonne les contrôles entre projets. `Infrastructure/MarketData/` distingue `Alpaca/`, `Databento/`, `CsvReaders/`, `TradingCalendars/` et `DataQuality/`. `Infrastructure/ExperimentTracking/` conserve les empreintes des expériences. |
| Interface utilisateur | `Console/` interprète les commandes et les options. Les trois fichiers restent à la racine du projet. |

Créer un sous-dossier lorsqu’un ensemble de fichiers forme une responsabilité identifiable. Un fichier isolé peut justifier un dossier si son rôle appartient à un domaine distinct, comme la vérification des données dans Application. Éviter les dossiers réservés à des développements hypothétiques. Avant de découper un moteur, identifier une règle testable ou une seconde utilisation concrète. Si les commandes de données doivent coordonner plusieurs sources, confier cette orchestration à Application.

### Compatibilité des renommages

Les consommateurs C# externes doivent mettre à jour les noms suivants et recompiler. Les commandes et les formats de données restent compatibles.

| Ancien type | Nom actuel |
|---|---|
| `BacktestEngine` | `EquityBacktestEngine` |
| `SyntheticSession` | `EquitySessionReplay` |
| `HistoricalReplay` | `EquityHistoricalReplay` |
| `AnnualStudy` | `AnnualEquityStudy` |
| `Performance` | `EquityPerformance` |
| `SimulatedBroker`, `SimulatedPosition` (internes) | `SimulatedEquityBroker`, `SimulatedEquityPosition` |
| `FuturesBroker`, `FuturesBrokerEvent` | `IchimokuFuturesBroker`, `IchimokuFuturesBrokerEvent` |
| `FuturesExecution`, `FuturesExecutionEvent` | `IchimokuFuturesExecution`, `IchimokuFuturesExecutionEvent` |

Les chemins relatifs entrent dans le calcul de [l’empreinte des sources](../src/QuantForge.Infrastructure/ExperimentTracking/ExperimentSourceIdentity.cs). Un déplacement suffit à changer cette empreinte. Conserver les anciens manifestes. Pour vérifier strictement un calcul antérieur, retrouver ses sources, ses chemins et ses binaires d’origine.

## Console et application

[Program.cs](../src/QuantForge.Console/Program.cs) gère les arguments, les sorties, l’annulation et les codes de retour. La console ne référence pas directement Backtesting. [QuantForge.Application](../src/QuantForge.Application/QuantForge.Application.csproj) orchestre les expériences sans accéder au terminal.

| Commandes | Dépendances et responsabilité |
|---|---|
| `validate`, `size` | Console et Core, contrôle ORB et dimensionnement |
| `normalize-market-data`, `validate-market-data`, `analyze-market-coverage` | Infrastructure, préparation et contrôle hors ligne des lots ES |
| `fetch-bars`, `compare-es-data`, `verify-es-provenance` | Infrastructure, avec contrôle des échéances dans Application pour la provenance |
| `experiment-run` | [ExperimentRunner](../src/QuantForge.Application/Experiments/ExperimentRunner.cs), définition individuelle pour ORB, Ichimoku ou ICT |
| `campaign-run`, `campaign-import`, `campaign-read`, `campaign-detail` | CampaignRunner exécute ou importe. CampaignStore persiste et relit les rapports |
| `explore`, `campaign-replay` | [ExplorationRunner](../src/QuantForge.Application/ParameterExploration/ExplorationRunner.cs), sélection de la stratégie par le plan, lots, reprise et vérification d’un essai |

En C#, utiliser `ExperimentRunner.Backtest(settings, options, historyPath)` pour le CSV de démonstration et `IctReplay.Run(block, settings)` pour ICT. Les chemins sont résolus depuis la racine du dépôt.

## Définition et sélection du parcours

[ExperimentDefinition](../src/QuantForge.Application/Experiments/ExperimentDefinition.cs) associe une stratégie à un mode, un protocole, une configuration et des entrées nommées. [DefinitionGrid](../src/QuantForge.Application/ParameterExploration/DefinitionGrid.cs) résout la définition liée. Une ligne JSONL désigne une définition par son chemin.

Le plan et sa définition liée sont chargés une fois pour choisir puis appeler l’adaptateur. Les contrôles d’empreintes restent actifs avant publication. Utiliser `ExplorationRunner.RunAsync(path, destination, options)`. Pour les stratégies d’ouverture, `EvaluateDecision` produit le motif et le signal éventuel.

## Adaptateurs de stratégies

Le [registre](../src/QuantForge.Application/Experiments/StrategyAdapter.cs) associe les stratégies et les grilles aux adaptateurs. Les définitions spécifient les entrées par nom. Le justificatif conserve les arguments dans un ordre stable.

- [OrbAdapter](../src/QuantForge.Application/Strategies/Orb/OrbAdapter.cs) prépare les séances, le backtest et les études annuelles. Les deux axes ORB obligatoires peuvent être complétés par les paramètres de risque et d’exécution.
- [IctAdapter](../src/QuantForge.Application/Strategies/Ict/IctAdapter.cs) exige une échéance explicite. Les grilles liées acceptent des blocs supplémentaires avec les mêmes contrôles de couverture.
- [IchimokuAdapter](../src/QuantForge.Application/Strategies/Ichimoku/IchimokuAdapter.cs) lie chaque mode aux pièces requises. Une grille et un essai individuel vérifient la même hypothèse de couverture.

Pour intégrer une stratégie, déclarer ses modes, la préparation du manifeste, l’exécution et la grille dans un adaptateur, puis l’inscrire dans le registre. La commande `experiment-run` est réutilisable. Les axes et les règles financières restent spécifiques. Une nouvelle structure de rapport demande une lecture adaptée dans [ReportMetrics](../src/QuantForge.Infrastructure/Reporting/ReportMetrics.cs), y compris pour les imports historiques. Prévoir des tests comparant le rapport individuel, la campagne et le rejeu, ainsi que les refus avant publication.

## Responsabilités des moteurs

| Composant | Responsabilité | Dépendances et précautions |
| --- | --- | --- |
| EquityBacktestEngine | Orchestration multi-séances actions, historique, règlement et rapport | Construit SyntheticDay, appelle EquitySessionReplay et accepte IntradayPlan |
| EquitySessionReplay | Orchestration d'une séance et sélection des entrées | Appelle SimulatedEquityBroker. Conventions de séance et données synthétiques |
| SimulatedEquityBroker | Ordres, positions, exécutions et risque actions | Réservations, classement et règlement propres au scénario |
| IchimokuReplay | Rejeu futures, indicateurs, stratégie, contrôles et rapport | IchimokuFuturesBroker, échéances, interruptions et ambiguïtés |
| IctReplayEngine | Chronologie M1/M5, contexte, signaux ICT et rapport | IctFuturesBroker. Ouverture et réception de minute traitées séparément |
| IctFuturesBroker | Ordres, position, sorties et risque futures ICT | Politique de stop, cible, glissement et surveillance propre à ICT |

Les stratégies proposent des signaux. Le moteur de risque peut refuser une entrée et doit laisser passer les sorties de protection. Un seul composant tient le solde et les réservations de chaque compte. Pour les actions, `IntradayPlan` permet de changer de stratégie en conservant les règles de règlement et d’exécution. Pour les futures, [FuturesAccount](../src/QuantForge.Backtesting/Futures/FuturesAccount.cs) partage la valorisation projetée. Ichimoku réserve dès la soumission et ICT au remplissage.

Avant de mutualiser une règle, comparer sur les mêmes observations l’ordre des événements, les instants de décision, les refus, les prix d’exécution et les soldes. Couvrir les changements de séance et d’échéance, les gaps et les ambiguïtés intraminute.

## Du plan au rapport

1. [ParameterSpace](../src/QuantForge.Application/ParameterExploration/ParameterSpace.cs) contrôle les axes, calcule le nombre d’essais et transforme un numéro en paramètres. [AxisComparison](../src/QuantForge.Application/ParameterExploration/AxisComparison.cs) écarte les couples incompatibles sans construire tout le produit cartésien. Le comptage ne consulte pas les observations de marché.
2. Préparer une seule fois les observations compatibles d’un bloc. Chaque essai recrée son compte, ses ordres, ses indicateurs et son moniteur. ICT recalcule le contexte des signaux. Aucune information ne doit être utilisée avant réception.
3. Les [contrats d’essai](../src/QuantForge.Backtesting/ParameterExploration/TrialContracts.cs) séparent la préparation, l’évaluation et la place dans le plan. Conserver les échecs et les arrêts incomplets. Le niveau de détail et le nombre de travailleurs ne déterminent pas l’identité scientifique.
4. [BatchExecution](../src/QuantForge.Application/ParameterExploration/BatchProcessing/BatchExecution.cs) coordonne des lots de 64 essais au maximum. [OrderedTrials](../src/QuantForge.Backtesting/ParameterExploration/OrderedTrials.cs) restitue les résultats dans l’ordre du plan. [BatchJournal](../src/QuantForge.Infrastructure/Reporting/BatchJournal.cs) permet de réutiliser les lots vérifiés. La préparation est refaite à la reprise.
5. Le catalogue conserve les mesures et les justificatifs. Le rejeu contrôlé vérifie les entrées, les paramètres, les mesures et la trace d’origine si elle existe. Si la comparaison échoue, isoler la divergence et conserver la campagne initiale intacte.

La [clé économique](guides/campagnes.md#regrouper-les-variantes-économiques) complète les identifiants historiques. Le [parcours ICT commun](../src/QuantForge.Backtesting/Futures/Ict/IctReplayEngine.Sessions.cs) partage les étapes de séance et la frontière d’arrêt. Les contrôles ES intraminute partagent la chronologie, tout en séparant la politique stricte et la variante à événements simultanés.

## Limites à vérifier

- **Futures.** La marge initiale supposée ne couvre ni les appels de marge de maintenance ni la liquidation par un courtier. La date de risque Ichimoku déduite de la liquidation UTC reste à rapprocher de la date de transaction CME.
- **Interruptions.** Un appel direct peut renseigner `ResolvedInterruption` sans transmettre les preuves contrôlées par le parcours de la console. Maintenir les contrôles de provenance et distinguer les règles strictes des variantes à horloges égales.
- **Chronologie.** Les calendriers ES peuvent précharger une séance. Avant toute évaluation prospective, vérifier la disponibilité de chaque observation en temps réel.
- **Mémoire.** Le contrôle de provenance peut matérialiser les partitions. La réserve des travailleurs ne fixe pas de limite absolue au processus. Mesurer sur le bloc et le niveau de détail prévus.

## Organisation des tests

Le projet xUnit unique [QuantForge.Tests](../tests/QuantForge.Tests/QuantForge.Tests.csproj) suit les responsabilités de `src/`. Pour retrouver un test, chercher le composant dont le comportement doit rester stable. Les sous-dossiers sont créés au premier besoin. Un déplacement physique conserve l’espace de noms et les méthodes de test.

| Dossier | Comportement contrôlé |
|---|---|
| `Core/` | Marché, indicateurs, risque, horloge et signaux des stratégies |
| `Backtesting/` | Exécution sur actions ou futures, courtiers, séances et essais préparés |
| `Application/` | Définitions, campagnes, grilles et parité des adaptateurs de stratégies |
| `Infrastructure/` | Fournisseurs, lecture CSV, calendriers, qualité des données, empreintes et rapports |
| `Console/` | Arguments, sorties, diagnostics et codes de retour |
| `TestSupport/` | Lancement de la console, répertoires isolés, définitions synthétiques et scénarios ICT |

Nommer le fichier et sa classe d’après le composant ou le contrat vérifié, avec le suffixe `Tests`. Par exemple, [IchimokuFuturesBrokerTests](../tests/QuantForge.Tests/Backtesting/Futures/Ichimoku/IchimokuFuturesBrokerTests.cs) suit le [courtier Ichimoku](../src/QuantForge.Backtesting/Futures/Ichimoku/IchimokuFuturesBroker.cs). Un test transversal reste auprès de la fonctionnalité vérifiée, même s’il utilise la console pour la déclencher. Les filtres xUnit portent sur les noms des classes et des méthodes. Pour cibler le courtier depuis la racine, utiliser `dotnet test QuantForge.slnx --filter FullyQualifiedName~IchimokuFuturesBrokerTests`.

Les [contrôles PowerShell](guides/commandes.md#vérifications-complémentaires-hors-solution) restent sous `tests/`. [Test-MeasureCosts.ps1](../tests/Test-MeasureCosts.ps1) vérifie les coûts. [Test-StudyOutputs.ps1](../tests/Test-StudyOutputs.ps1) vérifie l’écriture sans remplacement, le réimport d’une expérience synthétique, la publication des coûts et la vérification hors ligne du cache. Les deux utilisent des fichiers temporaires.

## Contrôles de parité

Les [tests de définition](../tests/QuantForge.Tests/Application/Experiments/ExperimentDefinitionTests.cs) comparent les parcours individuels et en grille. Les [tests du contrat d’exploration](../tests/QuantForge.Tests/Application/ParameterExploration/ExplorationContractTests.cs) distinguent les tentatives des variantes économiques. Les [tests de publication](../tests/QuantForge.Tests/Infrastructure/Reporting/CampaignPublicationTests.cs) vérifient le verrou transitoire et la collision de destination.

1. Exécuter les tests avec des observations synthétiques. Vérifier les refus, les arrêts, le risque et les soldes.
2. Pour une nouvelle série, figer les plans, les protocoles, les versions et les observations disponibles. Générer les rapports individuels sur ces entrées si une référence indépendante de la grille est nécessaire.
3. Vérifier le [rejeu détaillé](guides/campagnes.md#niveaux-de-détail-et-rejeu) à partir de la campagne créée. Comparer les métriques et, à détail identique, les traces et les justificatifs. Conserver les échecs et les comptes sans transaction.

## Mesures de parallélisme

Le [contrôle parallèle](../tools/benchmarks/MeasureParallel.cs) compare les calculs ORB sur données fictives avec plusieurs nombres de travailleurs. Le [catalogue](guides/commandes.md) précise la commande. Séparer temps de préparation, simulation, publication et consommation mémoire. Les mesures de la machine locale ne prédisent ni la capacité sur une autre source ni la rentabilité.
