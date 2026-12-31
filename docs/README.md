# Documentation QuantForge

Cet index regroupe les points d'entrée par usage. Les fiches historiques, protocoles figés et rapports sont conservés à leur emplacement : leurs liens et empreintes participent à la traçabilité. Les données de marché et rapports détaillés restent locaux dans `data/` et `results/`, exclus de Git.

## Reprendre le projet

- [Mémoire et décisions d'architecture](pilotage.md) ; [conventions C#](conventions-csharp.md).
- [Revue d'architecture actuelle](revue-architecture-etat.md) : limites et priorités de consolidation.
- [Journal de coordination](sprint-01.md) : chronologie des vagues, à lire depuis les entrées récentes pour connaître l'état actuel.

## Recherche Ichimoku ES 53

- [Décision de recherche](decision-recherche-ichimoku-es53.md) : résultats exploratoires, coûts et réserves.
- [Scénarios petit compte](resultats-petit-compte-ichimoku.md) et leur [protocole figé](protocole-petit-compte-ichimoku.md).
- [Étude des instruments et courtiers](etude-instruments-courtiers.md) : pistes à comparer, sans choix définitif ni connexion réelle.
- [Protocole de validation](protocole-validation-ichimoku.md), [sensibilité aux coûts](sensibilite-ichimoku-2021-2023.md) et [étude des limites de risque](risque-ichimoku-2021-2023.md).
- [Reconstruction ES](reconstruction-es-2021-2023.md), [format commun des bougies](format-donnees-backtest.md) et [comparaisons Databento](comparaison-databento-es.md).
- [Calendrier et lacunes](suivi-variante-seances-lacunes.md), [interruptions résolues](suivi-interruptions-resolues.md) et [audit des interruptions](audit-interruptions-intraminute.md).
- [Audit Julia](audit-julia-10.md) et [fiches des stratégies historiques](strategies-julia-10.md) : contexte des adaptations, sans preuve de reproduction exacte.

## Autres expériences et outils

- [Recherche actions intrajournalières](recherche-strategies-intraday.md), [comparaison ORB](comparaison-orb.md) et [historique synthétique](historique-synthetique.md).
- [Protocole Alpaca](protocole-alpaca.md) ; [données de la vague 7](data-07.md).
- [Protocole vague 8](protocole-08.md) ; [protocole vague 9](protocole-09.md), [VWAP](vwap-09.md) et [repli en tendance](pullback-09.md).
- [Sonde LEAN](lean-proof.md) et [écarts LEAN](lean-gap-review.md) : intégration distincte de la solution principale.

Les autres fichiers de ce répertoire détaillent les sources, règles ou résultats des expériences et sont reliés depuis ces points d'entrée. Un document de préparation ou une entrée ancienne du journal décrit l'état connu à sa rédaction : consulter les suivis récents avant d'en faire une priorité actuelle.
