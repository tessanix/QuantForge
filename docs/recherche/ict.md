# ICT causal sur futures

## Entrées et contrôles

Le [protocole de signal](../protocoles/ict/protocole-ict-causal-v1.md) utilise les informations disponibles à la clôture des bougies. Contrôler la chronologie, les échéances et la provenance des minutes et des statuts. Les prix ES tiennent lieu de prix MES, avec une liquidité et des coûts hypothétiques.

| Usage | Définition | Hypothèse |
|---|---|---|
| Pilote ESH3 | [Replay](../../configs/ict/experimentDefinitions/experiment-ict-esh3.json) | Calendrier strict |
| ESM3 | [Replay](../../configs/ict/experimentDefinitions/experiment-ict-esm3.json) | Calendrier strict et [risque assoupli](../protocoles/ict/protocole-ict-esm3-risque55-v1.md) |
| Minutes absentes | [Replay](../../configs/ict/experimentDefinitions/experiment-ict-gaps.json) | [Protocole de vérification](../protocoles/ict/protocole-ict-lacunes-v1.md) |

## Exploration

La [grille longue](../../configs/ict/parameterGrids/ict-grid-long.json) croise douze blocs et quatre profils de risque. Pour chaque bloc et chaque budget, comparer les deux réglages du verrou selon le [protocole](../protocoles/ict/protocole-ict-long.md). Un déclenchement bloque les entrées et préserve les sorties. La surveillance aux ouvertures, sorties et clôtures M1 peut manquer des extrêmes intraminute.

Suivre la [règle de couverture](../protocoles/ict/regle-lacunes-calendriers.md). Distinguer une période sans possibilité d’évaluer le signal d’une stratégie restée inactive. Ne pas additionner des comptes réinitialisés. Les fenêtres ont déjà servi en recherche et le risque assoupli a été proposé après observation.
