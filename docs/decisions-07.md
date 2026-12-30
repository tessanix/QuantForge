# Vague 7 — décisions d’ouverture

Le journal de séance conserve les types d’événements existants. Pour la stratégie ORB, la décision de sélection inclut les indicateurs observables à la fin de la plage initiale. Un signal retenu ne garantit ni le franchissement du seuil ni une exécution.

| Événement | Interprétation |
|---|---|
| Late | OpeningUnavailable. La bougie n’était pas disponible à la décision. Aucun indicateur de celle-ci n’est publié. |
| Filtered | Tous les filtres ORB en échec figurent dans reasons. |
| RankExcluded | CandidateLimitReached. Le signal est valide mais au-delà du nombre maximal de candidats, après tri décroissant par volume relatif puis par symbole. |
| Armed | Le prix de déclenchement figure dans priceUsd. |

Les prix et l’ATR sont en USD, les volumes en actions. Le volume relatif est le quotient du volume de la plage initiale par la moyenne des volumes des mêmes plages sur les séances précédentes. Les indicateurs ne changent ni le dimensionnement ni les coûts.

| Motif | Condition de refus |
|---|---|
| OpeningPriceTooLow | Ouverture inférieure ou égale à 5 USD |
| NonBullishOpening | Clôture de la plage inférieure ou égale à son ouverture |
| InsufficientAtr | ATR inférieur ou égal à 0,50 USD |
| InsufficientDailyVolume | Volume journalier moyen inférieur à 1 000 000 actions |
| InvalidMeanOpeningVolume | Volume moyen de la plage nul ou négatif. Le ratio reste nul au sens JSON, sans comparaison au seuil. |
| InsufficientRelativeVolume | Ratio strictement inférieur à minimumRelativeVolume |

Une stratégie personnalisée qui implémente uniquement Evaluate conserve son comportement. Le motif générique StrategyRejected signale alors un refus sans explication supplémentaire.
