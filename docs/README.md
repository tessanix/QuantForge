# Documentation QuantForge

Pour démarrer, lire le [README du projet](../README.md). Pour reprendre les travaux, consulter la [fiche de reprise](reprise.md), le [pilotage](pilotage.md) et les [conventions C#](conventions-csharp.md).

## Utiliser et maintenir la plateforme

| Besoin | Document |
|---|---|
| Trouver une commande, un script ou un contrôle complémentaire | [Catalogue des commandes](guides/commandes.md) |
| Définir un essai, explorer une grille, lire ou rejouer un résultat | [Campagnes et rapports](guides/campagnes.md) |
| Comprendre les responsabilités, les réservations et les contrôles de parité | [Architecture](architecture-backtests.md) |
| Acquérir et préparer les observations | [Sources de marché](donnees/sources-marche.md) et [format des données](guides/format-donnees-backtest.md) |
| Évaluer l’identité des contrats et les horaires | [Reconstruction ES](donnees/reconstruction-es-2021-2023.md), [comparaison Databento](donnees/comparaison-databento-es.md) et [calendrier CME](donnees/calendrier-cme.md) |
| Comprendre une interruption ou une minute absente | [Diagnostics ES](donnees/lacunes-interruptions.md) et [règle ICT](protocoles/ict/regle-lacunes-calendriers.md) |
| Vérifier une exécution sur un autre moteur | [Sondes synthétiques LEAN](guides/lean.md) |

Pour le parcours pédagogique, consulter la [feuille de route](learning/roadmap.md), le [mentorat](learning/mentor.md) et la [progression](learning/progression.md).

## Stratégies et protocoles

| Famille | Mode individuel | Grille |
|---|---|---|
| [ORB actions](recherche/orb.md) | [Exemple synthétique](protocoles/orb/historique-synthetique.md) | [Contrôle de parité](protocoles/orb/protocole-orb-grille-v1.md) |
| [ICT causal](recherche/ict.md) | [Règles de signal et de risque](protocoles/ict/protocole-ict-causal-v1.md) | [Blocs longs](protocoles/ict/protocole-ict-long.md) |
| [Ichimoku ES 53](recherche/ichimoku.md) | [Reconstruction et validation](protocoles/ichimoku/protocole-validation-ichimoku.md) | [Profils et hypothèses](protocoles/ichimoku/protocole-ichimoku-parite.md) |

Les [instruments](recherche/financement.md#instruments) et le [financement](recherche/financement.md#financement) restent ouverts. Vérifier les conditions commerciales avant de les utiliser.

## Protocoles et rejeux

Contrôler les sources [Alpaca](protocoles/donnees/protocole-alpaca.md) ou [CME](protocoles/donnees/protocole-dates-cme-statistiques.md) pour les études sur observations de marché. Les simulations synthétiques utilisent les fichiers fournis dans le dépôt. Le projet peut démarrer avec un dossier de résultats vide.

Conserver chaque nouvelle campagne et ses justificatifs ensemble. Pour reproduire un essai, préserver les données, le code, les binaires, les plans et les protocoles utilisés. Une modification de chemin ou de contenu peut empêcher le rejeu strict. Les [contrôles de parité](architecture-backtests.md#contrôles-de-parité) utilisent des entrées courantes.
