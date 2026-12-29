# Opening Range Breakout — plan de comparaison avant développement

Complément au [protocole général](recherche-strategies-intraday.md). Hypothèses à tester, sans résultat local. Horaires de New York. Une stratégie par simulation, achat seul, sans levier. Conserver les limites de cash réglé, de risque et les témoins T1 et T2 du protocole.

## Comparaison des durées

Le [tableau 3 de Zarattini, Barbon et Aziz](https://concretumgroup.com/wp-content/uploads/2026/02/A-Profitable-Day-Trading-Strategy-For-The-U.S.-Equity-Market.pdf) compare des portefeuilles acheteurs et vendeurs avec levier autorisé. Le classement change aussi avec la durée.

| Durée | Calcul terminé | Fin des entrées expérimentales | Rendement annualisé publié | Sharpe publié | Baisse maximale publiée |
|---|---|---|---:|---:|---:|
| 5 min | 9 h 35 | 10 h 30 | 41,6 % | 2,81 | 12 % |
| 15 min | 9 h 45 | 10 h 40 | 17,4 % | 1,43 | 11 % |
| 30 min | 10 h 00 | 10 h 55 | 2,3 % | 0,21 | 35 % |
| 60 min | 10 h 30 | 11 h 25 | 4,1 % | 0,40 | 21 % |

Les limites d'entrée sont nos choix. Donner 55 minutes à chaque variante conserve la référence à cinq minutes. Comparer aussi 5 et 15 minutes avec une fin commune à 10 h 30 pour mesurer l'effet de cette convention.

1. Pour chaque durée N, calculer le volume des N premières minutes divisé par la moyenne sur les mêmes N minutes des 14 séances précédentes. Reclasser chaque jour les bougies haussières admissibles de RVOL ≥ 1. Garder trois titres au maximum. Comparer les quatre stratégies entières.
2. Figer les candidats de 9 h 35 et garder cette liste pour une seconde simulation à 15 minutes. Changer uniquement le niveau de cassure et l'instant de disponibilité, avec échéance commune à 10 h 30. Conserver les candidats même si leur bougie de 15 minutes finit rouge. Aucun remplacement. Ne jamais utiliser la liste de 9 h 45 à 9 h 35.
3. Sur la référence 5 minutes, comparer le franchissement immédiat d'un échelon au-dessus du haut à une clôture d'une minute strictement au-dessus suivie d'un achat au prochain prix exécutable. Compter les pertes évitées, les gagnants manqués et les entrées plus chères.

## Sélection avant envoi des ordres

Base commune du protocole général avec prix supérieur à 5 $, volume journalier moyen sur 14 séances d'au moins un million et ATR de Wilder à 14 jours supérieur à 0,50 $. Garder un journal des exclusions et des signaux inexécutables.

| Essai indépendant sur la base 5 minutes | Modification unique | Mesure |
|---|---|---|
| Sélectivité | RVOL ≥ 2 au lieu de 1 avant classement | Jours et positions supprimés, gain net par séance |
| Écart d'ouverture | Exiger un écart positif ≥ 0,5 ATR par rapport à la clôture corrigée | Valeur supplémentaire du mouvement nocturne |
| Coûts | Exclure les candidats dont le coût estimé dépasse 25 % du risque de prix initial | Rentabilité nette et concentration résiduelle |
| Annonce, ultérieurement | Exiger une publication de résultats reçue depuis la clôture précédente et avant le classement | Apport de l'événement au-delà du RVOL |

Appliquer chaque filtre avant de retenir les trois premiers. Le seuil de coût est exploratoire. Estimer quantité, commissions et fourchette avec les données disponibles à la décision. Sans cotations, présenter une sensibilité aux coûts et réserver le verdict sur ce filtre. Ne jamais filtrer sur le glissement réalisé plus tard.

## Sorties à rejouer sur les mêmes entrées

Définir D = 0,10 × ATR quotidien antérieur. Stop initial à un D sous le prix d'achat exécuté. Liquidation cinq minutes avant la clôture pour toutes les positions restantes.

| Variante | Première condition de sortie en plus du stop initial et de la liquidation |
|---|---|
| Référence | Aucune |
| Cible | Vente complète à deux D de gain, sous réserve d'exécution |
| Temps | Après 30 minutes depuis l'achat, vendre si le prix est inférieur ou égal au prix d'achat |
| Suivi | Après une clôture minute à au moins +2 D, relever le stop à la plus haute clôture minute depuis l'achat moins 2 D, sans jamais l'abaisser. Actif à partir de la minute suivante |
| VWAP | Première clôture de cinq minutes après l'achat sous le VWAP cumulé de séance, vente au prochain prix exécutable |

Tester séparément un stop initial sous le bas de l'ouverture d'un échelon, sans objectif et avec quantité recalculée. La distance change le risque et parfois l'admissibilité de l'ordre. Consigner ce changement.

## Lecture des résultats

Rejouer les sorties à entrées figées pour comprendre leurs effets, puis simuler chaque portefeuille avec toutes ses contraintes. Les simulations à entrées figées sont diagnostiques. Mesurer les écarts de gain net par séance, les pertes extrêmes, la part des gains des cinq meilleurs jours et les mouvements favorables et défavorables avant liquidation. Inclure les jours sans signal.

Sur 2022–2023 puis 2024–2025, comparer chaque modification isolément à la référence. Limiter le test final 2026 à la référence et une seule concurrente définie avant ouverture de cette période. Documenter tous les essais. Si les écarts restent incertains, conserver la version simple pour observation uniquement. Vérifier les cas d'entrée et de stop dans la même minute avec des données plus fines. Aucun passage automatique au réel.
