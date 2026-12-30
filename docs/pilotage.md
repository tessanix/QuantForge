# Mémoire du projet

Le propriétaire définit objectifs et contraintes. La conversation principale coordonne le développement. Le fil Questions annexes sert aux explications ponctuelles. Les agents sont activés par mission. Les décisions durables sont consignées ici.

## Objectif et périmètre
Construire le week-end une plateforme de recherche locale pour un développeur basé à Paris. Cible à terme de moins de 3 h de maintenance par semaine. Budget de services de 50 à 100 €/mois maximum. Capital envisagé de 2 000 €. Les 1 000 €/mois souhaités à terme restent une ambition sans rendement démontré.

Premier scénario de recherche : actions ordinaires américaines, achat seul, sans levier, sorties en séance. IBKR cash envisagé. Les limites expérimentales figurent dans le [protocole](recherche-strategies-intraday.md). Voir aussi les [comparaisons ORB](comparaison-orb.md). Premier pilote historique AAPL de mars 2023 vérifié, sans transaction. Voir le suivi de la vague 6.

## Décisions d'architecture
| Décision | Motif et conséquence |
|---|---|
| ADR-001 · .NET 10 et C# 14 | Cible commune avec LEAN, centralisée dans Directory.Build.props |
| ADR-002 · Monolithe modulaire | Exploitation locale simple, extraction de services si un besoin mesuré apparaît |
| ADR-003 · Adaptateur LEAN | Domaine indépendant, préserver les mêmes règles en simulation et en exécution. Sonde isolée tant que les dépendances signalées restent à examiner |
| ADR-004 · Console et JSON strict | Expériences scriptables, rejet des paramètres inconnus ou dupliqués |
| ADR-005 · Unités explicites | decimal pour prix et budgets, long pour volumes, double pour statistiques. UTC pour les instants, calendrier de New York pour les séances |
| ADR-006 · Traçabilité | Distinguer signal, décision, ordre, exécution partielle et position. Journaliser les refus et les informations disponibles à la décision |
| ADR-007 · Reproductibilité | Conserver version du code, configuration, données, coûts, graines et résultats, y compris les échecs |
| ADR-008 · Catalogue | Recherche → backtest → simulation prospective → éligible → actif → suspendu ou archivé. Versionner les modifications, conserver les échecs |
| ADR-009 · Risque | Centraliser les réservations de cash et de risque. Surveiller séparément incidents techniques, pertes et dérive statistique. Suspension automatique envisagée, réactivation et remplacement soumis à validation humaine |
| ADR-010 · Coordination | Missions limitées et revues indépendantes selon [AGENTS.md](../AGENTS.md) |

## Feuille de route
1. Fondations du domaine, dimensionnement, horloge injectable et tests.
2. Adaptateur et rejeu d'une séance synthétique, puis contrôle de la qualité des données historiques.
3. ORB de référence et témoins, frais et glissement, portefeuille et rapports par expérience.
4. Simulation prospective, suivi des stratégies en parallèle, alertes et rapprochement. Examiner les stratégies alternatives et le ML sur leur apport net.
5. Le passage au réel fera l'objet d'une décision distincte. Prévoir la possibilité de rester entièrement en liquidités.

Consulter le [suivi des travaux](sprint-01.md) avant de reprendre une tâche.
## ADR-011 · Option C
Le moteur spécialisé reste propriétaire. LEAN intervient comme contrôle indépendant hors solution. La décision sur le courtier réel reste ouverte. Conserver une seule autorité sur les réservations et le solde de chaque simulation.

## Vague 7 — état de référence
Le portefeuille ORB V1 a été rejoué sur dix actions en 2023. Voir [le bilan](sprint-01.md). Les paramètres restent inchangés. Aucun ordre réel. Conserver 2026 pour la validation hors échantillon. Le suivi annuel des décisions utilise des prix bruts, un règlement T+2 et une suspension persistante au seuil de drawdown intrajournalier.

## Vague 8 — décision de recherche
Maintenir ORB V1 comme témoin. Aucune variante retenue pour le réel. [Protocole](protocole-08.md) et [bilan](sprint-01.md). Les signaux vendeurs restent dans une étude séparée. Les prix de sortie simulés, les coûts unitaires et la composition des transactions après suspension conditionnent les résultats. Conserver 2026 hors échantillon.

## Vague 9 — diversification

Comparer les familles isolément. Aucune variante retenue. Les deux nouveaux indicateurs minute sont dans Core/Strategies. IntradayPlan associe le nom et la variante à une fonction Observe, puis calcule le premier instant admissible à partir de bougies terminées. SimulatedBroker classe les signaux simultanés et applique la capacité quotidienne au fil de la séance. Les coûts, risques, sorties et règlements restent communs. Inutile de dupliquer le moteur par stratégie. [Protocole](protocole-09.md) et [résultats](sprint-01.md). Préserver 2026.
