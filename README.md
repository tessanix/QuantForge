# QuantForge

QuantForge est une plateforme locale de recherche en .NET 10 et C# 14. Elle simule des stratégies sur actions et futures sans envoyer d’ordre réel. Aucune stratégie n’a fait l’objet d’une validation prospective.

[Documentation](docs/README.md) · [Commandes et outils](docs/guides/commandes.md) · [Architecture](docs/architecture-backtests.md) · [Reprise](docs/reprise.md) · [Décisions](docs/pilotage.md) · [Collaboration](AGENTS.md)

## Démarrage

Depuis la racine du dépôt, utiliser le SDK .NET 10 et le runtime .NET 10. Les exemples ci-dessous utilisent des données fictives versionnées. Ils ne nécessitent ni clé de marché ni compte de courtage.

```powershell
dotnet build QuantForge.slnx
dotnet test QuantForge.slnx
dotnet run --no-build --project src/QuantForge.Console -- validate configs/orb/strategyProfiles/orb-v1.json
dotnet run --no-build --project src/QuantForge.Console -- size configs/orb/strategyProfiles/orb-v1.json configs/examples/sizing-example.json
```

Le scénario de dimensionnement donne cinq actions à 100 USD, un stop théorique à 99,70 USD, 0,90 USD de coûts estimés et 2,40 USD de risque prévu. Une quantité nulle signifie que les plafonds ne permettent aucune entrée. Un stop ne garantit pas la perte maximale.

Les [conventions de rangement](docs/guides/commandes.md#où-ranger-les-fichiers) distinguent les exemples synthétiques, les entrées par stratégie, les données locales et les outils. Les grilles de recherche se trouvent dans `configs/<stratégie>/parameterGrids/`.

## Choisir une commande de recherche

| Besoin | Commande | Entrée |
|---|---|---|
| Vérifier une configuration ou dimensionner une position ORB | `validate`, `size` | Configuration et, pour le calcul, scénario |
| Exécuter un essai | `experiment-run` | [Définition JSON](configs/examples/orb/experiment-orb-demo.json) |
| Exécuter une liste d’essais | `campaign-run` | [Plan JSONL](configs/examples/orb/campaign-definition-demo.jsonl) |
| Compter ou explorer des combinaisons | `explore` | [Grille paramétrique](configs/examples/orb/grid-parameters-demo.json) |
| Lire une campagne ou examiner un essai | `campaign-read`, `campaign-detail` | Dossier de campagne, numéro pour le détail |
| Rejouer un candidat de grille | `campaign-replay` | Dossier, numéro et nouvelle destination |
| Importer des rapports locaux | `campaign-import` | Dossiers source et destination |
| Préparer et contrôler un lot ES | `normalize-market-data`, `validate-market-data`, `analyze-market-coverage` | [Commandes hors ligne](docs/guides/commandes.md#préparer-et-contrôler-un-lot-databento-es) |
| Acquérir ou contrôler des observations | `fetch-bars`, `compare-es-data`, `verify-es-provenance` | [Sources](docs/donnees/sources-marche.md) et [format des données](docs/guides/format-donnees-backtest.md) |

## Lancer un backtest

Une [définition](docs/guides/campagnes.md#définition-commune) précise la stratégie, le mode, le protocole, la configuration et les entrées. Les chemins sont relatifs à la racine du dépôt.

```powershell
dotnet run --no-build --project src/QuantForge.Console -- experiment-run configs/examples/orb/experiment-session.json
dotnet run --no-build --project src/QuantForge.Console -- experiment-run configs/examples/orb/experiment-orb-demo.json
```

Le rapport JSON est envoyé sur la sortie standard. Ajouter `--manifest <nouveau-fichier.json>` pour conserver les justificatifs. Voir les [hypothèses du jeu synthétique](docs/protocoles/orb/historique-synthetique.md).

## Explorer une grille

Le [plan avec contraintes](configs/examples/orb/grid-constraints-demo.json) produit 64 combinaisons. Le filtre de risque en écarte 16. Utiliser `--count` seul, sans option de simulation. Vérifier ce nombre avant de lancer les 48 simulations dans un dossier neuf.

```powershell
dotnet run --no-build --project src/QuantForge.Console -- explore configs/examples/orb/grid-constraints-demo.json --count
dotnet run --no-build --project src/QuantForge.Console -- explore configs/examples/orb/grid-constraints-demo.json results/campaigns/demo-01 --detail Summary --workers 2
```

`--count` vérifie la structure et les axes. L’exécution contrôle ensuite les données. Le [guide des campagnes](docs/guides/campagnes.md) décrit les profils de risque, les exclusions, la reprise et la mémoire.

## Consulter les résultats

Ouvrir `results/campaigns/demo-01/index.html` hors ligne ou lire les résultats depuis la console. Le numéro d’essai commence à 1 après exclusions.

```powershell
dotnet run --no-build --project src/QuantForge.Console -- campaign-read results/campaigns/demo-01
dotnet run --no-build --project src/QuantForge.Console -- campaign-detail results/campaigns/demo-01 4
dotnet run --no-build --project src/QuantForge.Console -- campaign-replay results/campaigns/demo-01 4 results/campaigns/demo-01-essai-4
```

Le rejeu détaillé vérifie les mesures du candidat. Il exige les mêmes sources, binaires et entrées. Garder les campagnes existantes intactes et choisir une nouvelle destination pour chaque exécution.

| Code retour | Interprétation |
|---|---|
| 0 | Succès |
| 1 | Entrée ou option invalide, erreur ou expérience incomplète |
| 2 | Commande, nombre d’arguments ou position de la destination incorrects |
| 3 | Exploration interrompue ou mise en pause |

## Architecture et recherche

La console transmet les demandes à Application. Core porte les règles métier, Backtesting simule les comptes et les exécutions, Infrastructure lit les données et conserve les preuves. Les [comparaisons avec LEAN](docs/guides/lean.md) restent isolées de la solution principale.

- [ORB actions](docs/recherche/orb.md) couvre le témoin quotidien et ses variantes.
- [ICT causal](docs/recherche/ict.md) décrit le verrou de drawdown et les limites de couverture.
- [Ichimoku ES 53](docs/recherche/ichimoku.md) compare les hypothèses de capital, de coûts et de marge.

Le démarrage, les tests et les exemples synthétiques fonctionnent sans campagne antérieure. La première exploration crée sa destination. Pour les plans JSONL, chaque ligne doit référencer une définition.

Les données de marché et les rapports détaillés restent locaux dans `data/` et `results/`, exclus de Git. Les historiques exploratoires nécessitent les fichiers autorisés correspondants. Ne jamais versionner de secrets. Les tests synthétiques vérifient le logiciel. Ils ne démontrent aucune rentabilité.
