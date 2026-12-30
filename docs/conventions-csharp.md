# Conventions C#

Les noms métier restent en anglais. La lisibilité guide le choix des noms et des abstractions.

## Signatures

À partir de quatre paramètres, placer chaque paramètre sur sa propre ligne, avec la parenthèse fermante et l’accolade sur une même ligne. Cette règle concerne les méthodes, constructeurs et constructeurs primaires disposant d’un corps. Les déclarations sans corps se terminent par une parenthèse et un point-virgule. Les signatures plus courtes peuvent être réparties sur plusieurs lignes si nécessaire.

    public static BacktestReport Run(
        OpeningRangeBreakoutSettings settings,
        BacktestOptions options,
        IEnumerable<HistoryRow> source,
        SessionSchedule schedule
    ) {
        // ...
    }

## Nommage

Les champs privés, y compris statiques et readonly, utilisent _camelCase. Les constantes utilisent PascalCase. Les propriétés publiques, types et méthodes utilisent PascalCase. Les paramètres et variables locales utilisent camelCase. Les paramètres de constructeurs primaires restent des paramètres, sans préfixe.

## Revue

Le fichier .editorconfig fournit une suggestion de nommage pour les champs privés. Les signatures sont vérifiées en revue, le seuil de paramètres ne pouvant pas être exprimé dans ce fichier. Le rôle code_reviewer inspecte les fichiers modifiés à chaque vague, signale les écarts avec leurs emplacements et distingue les défauts de comportement des remarques de style. Le coordinateur vérifie les corrections et les tests.
