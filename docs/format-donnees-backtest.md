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

Pour les OHLCV Databento utilisés ici, le timestamp de début de barre se fonde sur `ts_recv` des transactions fournisseur, et non nécessairement sur l’heure d’événement de chaque transaction. Une transaction précédant la fermeture peut donc être reçue après celle-ci et contribuer à une bougie horodatée pendant la pause. Un cas vérifié et ses limites figurent dans [audit-calendrier-es-2021-2023.md](audit-calendrier-es-2021-2023.md). Ne pas confondre réception fournisseur, disponibilité de la barre complète et réception par la stratégie.

## Identité et provenance

Un manifeste de partition doit identifier au minimum : version du format, identifiant stable de l’instrument, symbole et échéance bruts quand applicables, classe d’actif, marché, devise, unité et pas de prix, unité de volume, granularité, fournisseur et jeu source, nature et version de l’ajustement, bornes UTC début inclus et fin exclue, méthode d’horodatage et hypothèse de disponibilité, nombre de lignes, empreintes SHA-256 de la source et du fichier normalisé, ainsi que version de la transformation. Pour les actions, documenter également la convention d’ajustement des opérations sur titres et les changements de symbole.

Un contrôle spécialisé ES Databento vérifie maintenant les manifestes des partitions, leurs empreintes, les identifiants de contrat, la conversion ligne à ligne et la sélection exacte pour le rejeu. Il compare aussi l'identifiant déclaré par le manifeste de statut. La commande autonome `verify-es-provenance <bougies.csv> <séances.json> <échéances.json> <manifeste-status.json> <répertoire-normalisé> <répertoire-brut>` produit les empreintes des fichiers utilisés. Elle contrôle une cohérence locale, sans authentifier le fournisseur ni certifier l'exhaustivité ; elle ne lit pas les fichiers de statut eux-mêmes. La commande `ichimoku-csv-v1-provenance` ajoute ce contrôle à la procédure diagnostique et vérifie aussi les fichiers de statut. Les lecteurs génériques et les autres fournisseurs ne valident pas encore ces manifestes ; ce contrôle spécialisé ne certifie pas un catalogue générique.

L’identité métier ne se résume pas au ticker. Pour les futures, ES désigne une famille et ESH1 une échéance précise ; un contrat continu est une vue issue d’une règle de raccord, pas un contrat brut unique. Les séries ajustées et non ajustées, fournisseurs ou versions différents ne doivent pas être mélangés sans transformation documentée.

## Organisation des fichiers

Les fichiers bruts restent inchangés et les données normalisées sont partitionnées par fournisseur, instrument, échéance pour les futures, résolution et période lorsque nécessaire. Un catalogue pourra présenter aux stratégies une vue chronologique unique pour un symbole et une plage, en vérifiant les identités, les bornes, les doublons et les chevauchements. Une fusion physique en un seul fichier reste possible comme export dérivé, accompagné de ses segments et de sa provenance ; elle ne remplace pas les partitions d’origine. Ce choix facilite les mises à jour, les réparations locales et l’audit tout en donnant l’usage d’une série unique.

Les archives, catalogues contenant des données fournisseur et rapports restent dans data/ ou results/, ignorés par Git. Aucune conversion n’écrase les sources existantes. Les formats existants restent utilisables jusqu’aux tests de parité des adaptateurs.
