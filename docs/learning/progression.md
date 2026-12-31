# Progression du développeur

[Profil](mentor.md) · [Feuille de route](roadmap.md)

## Point de reprise

Parcours Julia → QuantForge. Repartir du [pilote ICT ESH3](../resultats-ict-risque-assoupli-v1.md) et expliquer les 64 propositions, 63 refus et une transaction. Suivre [IctEntry](../../src/QuantForge.Core/Strategies/IctEntry.cs) → [IctReplayEngine.Evaluate](../../src/QuantForge.Backtesting/IctReplayEngine.cs) → [IctFuturesBroker](../../src/QuantForge.Backtesting/IctFuturesBroker.cs). Repérer qui décide de la taille et à quel moment le prix devient disponible. Puis comparer au [petit compte Ichimoku](../resultats-petit-compte-ichimoku.md). Compréhension à vérifier avant de poursuivre les variantes.

## Points antérieurs

Vague 4 — ATR de Wilder compris (réutilisation de la valeur précédente). Lien horaire/prix CSV identifié. À consolider : secondes depuis 9 h 30, adaptation du lecteur CSV, motifs C# and/or et retrait du volume le plus ancien. Revoir pourquoi Add intervient après la séance simulée.

Vague 2 — [journal du sprint](../sprint-01.md). Revue guidée du parcours ALFA et de RiskBook.Reserve. À vérifier avec le développeur avant de valider la compréhension de RISK-002 — expliquer ce qui arrive si le calcul de taille sort du verrou, puis distinguer deux signaux concurrents du rejeu de la même décision. Étudier ensuite Cancel et Close.

## Bilan des exercices A à J

Les niveaux reflètent les réponses données durant les échanges. Une explication reçue ne suffit pas pour conclure à une maîtrise autonome.

| Notion | Niveau | Observation |
|---|---|---|
| Concurrence et parallélisme | Bases comprises | Les deux appels bloquants de G ont été correctement identifiés comme successifs. |
| Suspension avec await | Compris | Exercice I réussi. Task.CompletedTask laisse continuer la méthode et le délai incomplet la suspend. |
| Task.WhenAll | Compris | Dans J, distinction correcte entre ordre des réponses et ordre du tableau retourné. |
| Délais qui se chevauchent | À consolider | Dans J, AAPL démarre à 2 s et finit à 4 s. À 2,5 s NVDA et AAPL restent en attente. Tracer début et fin avant de calculer la durée. |
| Ordre des continuations | À consolider | Dans H, deux délais identiques démarrés successivement ne garantissent pas l’ordre de reprise. |
| Threads et attente asynchrone | Bases comprises | Pas de thread dédié par délai. Le thread de reprise peut changer. |
| Machine à états, ordonnanceur, chemin critique | Découverts | Explications vues. Rechercher un exemple dans le projet. |
| Course critique et atomicité | À pratiquer | Exemple de double réservation présenté. Exercice de réservation en attente. |

## Prochaine vérification

Deux demandes de 700 sur un solde de 1 000 vérifient le solde avant un délai asynchrone, puis le débitent. Expliquer pourquoi les deux peuvent être acceptées, même sur un seul thread. Proposer un invariant et un test reproductible sans dépendre de la durée du délai.

Pour les prochaines mises à jour, distinguer découverte, compréhension démontrée, pratique personnelle et maîtrise autonome. Noter le composant ou le test qui justifie un changement de niveau.
