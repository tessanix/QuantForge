# Ichimoku ES 53 adapté

La [définition Observed](../../configs/ichimoku/experimentDefinitions/experiment-ichimoku-observed.json) utilise un calendrier déduit des observations. La [grille des dix profils](../../configs/ichimoku/parameterGrids/ichimoku-grid-es.json) fait varier le risque, les frais et le glissement. Pour comparer une exécution individuelle à sa grille, utiliser le [protocole de parité](../protocoles/ichimoku/protocole-ichimoku-parite.md) à versions et données identiques.

## Conditions d’interprétation

- Les [règles de validation](../protocoles/ichimoku/protocole-validation-ichimoku.md) distinguent le témoin exploratoire de la [reconstruction par échéance](../donnees/reconstruction-es-2021-2023.md).
- Vérifier les pauses, les séances réduites, les changements de contrat et les [interruptions](../donnees/lacunes-interruptions.md). Une variante diagnostique doit garder ses propres conventions.
- La marge initiale, les frais, le glissement et le recours aux prix ES pour MES sont des hypothèses. Les comptes simulés ne démontrent ni l’accessibilité avec 2 000 EUR ni la rentabilité. Le drawdown maximal comparable à ICT reste indisponible dans le rapport individuel.

Les données de 2021 à 2023 sont exploratoires. Aucune validation prospective.
