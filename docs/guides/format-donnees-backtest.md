# Format de bougies pour les backtests — v1

## But et statut

Le format v1 est un contrat commun de bougies OHLCV terminées, indépendant du fournisseur et de la stratégie. Un lecteur générique est implémenté dans Infrastructure ; les stratégies existantes doivent être raccordées et vérifiées une par une. Ce format ne prétend pas transporter les transactions élémentaires, le bid/ask, le carnet, les fondamentaux ou les opérations sur titres. Ces données exigent leurs propres types. Le modèle Candle actuel impose des prix strictement positifs : v1 ne couvre donc pas les périodes ou instruments à prix nul ou négatif.

## Fichier de bougies

CSV UTF-8, virgule comme séparateur, point décimal invariant et lignes CRLF. Un fichier représente une partition d’un seul instrument, fournisseur, résolution, convention d’ajustement et jeu de données. Première ligne exacte :

```text
open_time_utc,close_time_utc,available_at_utc,open,high,low,close,volume
```

Les instants sont ISO 8601 UTC avec suffixe Z, précision jusqu’à sept décimales de seconde. La bougie couvre [open_time_utc, close_time_utc[ ; available_at_utc indique la première disponibilité supposée ou démontrée, jamais avant la clôture. Les prix sont décimaux positifs, dans l’unité de prix déclarée ; le volume est un entier non négatif dans l’unité déclarée. Les prix doivent respecter low ≤ min(open, close) ≤ max(open, close) ≤ high. Les lignes sont ordonnées, sans chevauchement ni disponibilité rétrograde ; les doublons sont refusés. Une lacune ne produit aucune ligne artificielle.

La conversion de données horodatées en nanosecondes doit être exacte ou documenter une règle de précision ; on ne supprime pas silencieusement des fractions non nulles. La disponibilité à la clôture est une hypothèse lorsque le fournisseur ne permet pas de l’établir. Le calendrier du marché et les échéances sont des données séparées, pas des propriétés déduites d’une bougie manquante.

Pour les OHLCV Databento utilisés ici, le timestamp de début de barre se fonde sur `ts_recv` des transactions fournisseur, et non nécessairement sur l’heure d’événement de chaque transaction. Une transaction précédant la fermeture peut donc être reçue après celle-ci et contribuer à une bougie horodatée pendant la pause. Un cas vérifié et ses limites figurent dans [audit-calendrier-es-2021-2023.md](../protocoles/ichimoku/audit-calendrier-es-2021-2023.md). Ne pas confondre réception fournisseur, disponibilité de la barre complète et réception par la stratégie.

## Identité et provenance

Un manifeste de partition doit identifier au minimum : version du format, identifiant stable de l’instrument, symbole et échéance bruts quand applicables, classe d’actif, marché, devise, unité et pas de prix, unité de volume, granularité, fournisseur et jeu source, nature et version de l’ajustement, bornes UTC début inclus et fin exclue, méthode d’horodatage et hypothèse de disponibilité, nombre de lignes, empreintes SHA-256 de la source et du fichier normalisé, ainsi que version de la transformation. Pour les actions, documenter également la convention d’ajustement des opérations sur titres et les changements de symbole.

Un contrôle spécialisé ES Databento vérifie maintenant les manifestes des partitions, leurs empreintes, les identifiants de contrat, la conversion ligne à ligne et la sélection exacte pour le rejeu. Il compare aussi l'identifiant déclaré par le manifeste de statut. La commande autonome `verify-es-provenance <bougies.csv> <séances.json> <échéances.json> <manifeste-status.json> <répertoire-normalisé> <répertoire-brut>` produit les empreintes des fichiers utilisés. Elle contrôle une cohérence locale, sans authentifier le fournisseur ni certifier l'exhaustivité ; elle ne lit pas les fichiers de statut eux-mêmes. Le mode Ichimoku `Provenance` ajoute ce contrôle à la procédure diagnostique et vérifie aussi les fichiers de statut. Les lecteurs génériques et les autres fournisseurs ne valident pas encore ces manifestes ; ce contrôle spécialisé ne certifie pas un catalogue générique.

L’identité métier ne se résume pas au ticker. Pour les futures, ES désigne une famille et ESH1 une échéance précise ; un contrat continu est une vue issue d’une règle de raccord, pas un contrat brut unique. Les séries ajustées et non ajustées, fournisseurs ou versions différents ne doivent pas être mélangés sans transformation documentée.

## Organisation des fichiers

Les fichiers bruts restent inchangés et les données normalisées sont partitionnées par fournisseur, instrument, échéance pour les futures, résolution et période lorsque nécessaire. Un catalogue pourra présenter aux stratégies une vue chronologique unique pour un symbole et une plage, en vérifiant les identités, les bornes, les doublons et les chevauchements. Une fusion physique en un seul fichier reste possible comme export dérivé, accompagné de ses segments et de sa provenance ; elle ne remplace pas les partitions d’origine. Ce choix facilite les mises à jour, les réparations locales et l’audit tout en donnant l’usage d’une série unique.

Conserver les archives de marché, les catalogues fournisseur et les manifestes de provenance dans `data/`. Réserver `results/` aux nouvelles sorties. Ces deux répertoires sont ignorés par Git. Une conversion doit conserver les sources intactes. Les formats existants restent utilisables jusqu’aux tests de parité des adaptateurs.

## Rejeu Ichimoku synthétique

Le mode `Replay` de la stratégie Ichimoku reçoit le chemin des minutes JSON dans `inputs.data`. Chaque minute doit fournir le calendrier et la séance précédente sous la forme IchimokuReplayMinute. Voir la [fiche Ichimoku](../recherche/ichimoku.md). Les coûts de cette configuration sont hypothétiques.

## CSV ES et échéances explicites

Le mode Ichimoku `Calendar` prend un CSV limité exactement aux séances fournies, un calendrier de séances et un manifeste d’échéances. Il suppose les dates du CSV en UTC au début de la minute. Le calendrier et le manifeste doivent provenir de sources contrôlées indépendamment.

Dans la [définition](campagnes.md#définition-commune), renseigner `inputs.data`, `inputs.sessions` et `inputs.rolls`.

Les séances JSON portent openUtc, closeUtc et liquidationBarStartUtc, en UTC, fin exclue. Les segments portent contractId, startUtc, endUtc et knownAtUtc, en UTC. Les segments sont contigus, connus au plus tard au début et couvrent les minutes. Au moins deux séances complètes sont exigées. Une minute manquante ou hors calendrier interrompt le rejeu. La disponibilité est supposée à la fin de chaque minute.

Une séance peut préciser breaks, tableau optionnel de pauses internes avec startUtc et endUtc en UTC, début inclus et fin exclue. Chaque pause doit être strictement à l’intérieur de la séance ; une barre pendant la pause ou une liquidation prévue durant celle-ci est refusée. La séance reste entière pour le calcul de la séance précédente. Les pauses doivent provenir d’un calendrier vérifié et ne doivent pas servir à masquer des minutes manquantes.

Les contrôles suivants concernent les données ES Databento.

| Commande ou mode Ichimoku | Contrôle | Limite principale |
| --- | --- | --- |
| `verify-es-provenance` | Bougies, échéances et manifestes locaux | Ne vérifie pas le contenu du flux de statuts |
| `Provenance` | Provenance et statuts dans le rejeu diagnostique | Refuse les interruptions imprévues |
| `Resolved` | Autorise une interruption résolue à plat sous conditions | Refuse tout engagement actif |
| `EqualEvents` | Variante pour certaines heures d'événement égales | Définie après observation ; refuse tout engagement actif |

Voir le [suivi des interruptions](../donnees/lacunes-interruptions.md#suivi--rejeu-diagnostique-des-interruptions-résolues) et [variante des heures égales](../protocoles/ichimoku/variante-statuts-horloge-egale.md). Ces contrôles ne prouvent ni l'exhaustivité des flux ni les fills MES, et aucun backtest reconstruit complet n'est validé. La syntaxe complète apparaît dans l'aide de la console.

Une variante diagnostique distincte est décrite dans [le suivi des séances avec lacunes](../donnees/lacunes-interruptions.md#variante-séances-réduites-et-minutes-sans-bougie--suivi). Le mode `Diagnostic` exige des horaires déclarés connus avant chaque séance, une hypothèse explicite de complétude, des statuts et leur manifeste. Ces éléments ne prouvent pas automatiquement l’authenticité ou la complétude du flux ; le rejeu strict reste la référence par défaut.

Le manifeste ne prouve pas l’échéance du fichier, ni son absence d’ajustement. À chaque changement, les indicateurs sont réinitialisés et la séance précédente issue de l’ancien contrat est écartée. Si une position ou un ordre existe, le rejeu s’arrête. Aucune opération de roulement ni coût de double exécution n’est simulé. Le nouvel échéancier doit être renseigné depuis les données et le calendrier vérifiés, pas déduit du symbole ES.

## Rejeu ES exploratoire, échéance inconnue

    dotnet run --project src/QuantForge.Console -- experiment-run configs/ichimoku/experimentDefinitions/experiment-ichimoku-observed.json

Le mode `Observed` regroupe les bougies observées à 22 h UTC, marque chaque lacune et applique une convention intraminute exploratoire. La série ne précise pas les échéances. Utiliser uniquement des données autorisées. Les coûts fournis sont fictifs.

## Comparaison ES avec Databento

La demande de coût gratuite et le comparateur OHLCV sont décrits dans [la comparaison Databento](../donnees/comparaison-databento-es.md). Le CSV Databento doit être un export en points avec symbole et horodatages UTC lisibles. Vérifier les droits et le coût du compte avant le téléchargement.
