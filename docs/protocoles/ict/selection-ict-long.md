# Sélection des blocs longs ICT

Sélection rétrospective sur les treize partitions ES locales 2021–2023. Les longueurs sont maximales dans les limites du calendrier et des contrôles ci-dessous. Aucun résultat de performance n'intervient dans le choix.

## Règle de sélection

Pour chaque échéance, examiner tous les lundis de séance dans le manifeste. Avancer de séance en séance du lundi au vendredi sans en sauter aucune. Les horaires hypothétiques vont de 18 h la veille à 17 h New York, fin exclue. Le décalage UTC suit le fuseau America/New_York. La liquidation est prévue à 16 h 45 et la connaissance du calendrier entier est supposée une minute avant la première ouverture. Aucune pause interne n'est modélisée. Les semaines de cinq séances ont des bornes explicites et la dernière peut être partielle.

Le contrôle par script Node en lecture locale compare les empreintes SHA-256 des fichiers de statut et des partitions normalisées aux manifestes, les identifiants déclarés, les nombres de lignes et l'unicité des débuts de minute. Arrêter la fenêtre avant la première séance hors partition, sans ouverture, liquidation ou dernière minute, ou précédée d'une barre hors séance dans le parcours. Accepter les minutes internes absentes selon la [règle de recherche](regle-lacunes-calendriers.md). Exiger les statuts d'ouverture et de clôture et écarter les interruptions selon les heures d'événement et de réception, y compris les états inconnus. La console refait son contrôle strict de statut avant chaque simulation. L'[audit des calendriers](../ichimoku/audit-calendrier-es-2021-2023.md) expose les limites des sources. Ni la connaissance effective des horaires ni la complétude du flux ne sont démontrées.

Par échéance retenir le parcours le plus long avec au moins six séances, à égalité le premier. Conserver même les parcours sans semaine utilisable pour mesurer l'indisponibilité. Parmi les autres parcours sans recouvrement avec le premier, retenir aussi celui qui maximise les séances précédées d'une semaine entière sans lacune si ce nombre dépasse celui du bloc principal. À égalité privilégier la longueur puis le premier départ. Les calendriers de ces compléments portent le suffixe `-reference-sessions.json`. Les comptes restent séparés.

## Inventaire avant calcul

La dernière colonne compte les séances dont la semaine précédente entière est présente sans minute absente. Elle donne une borne supérieure pour la disponibilité. D'autres références et indicateurs peuvent encore manquer.

| Bloc | Séances de début et fin | Séances | Minutes absentes | Séances avec référence hebdomadaire |
| --- | --- | ---: | ---: | ---: |
| ESU1 | 12 juillet au 3 septembre 2021 | 40 | 17 | 5 |
| ESZ1 | 4 octobre au 24 novembre 2021 | 38 | 13 | 10 |
| ESH2 | 27 décembre 2021 au 14 janvier 2022 | 15 | 5 | 5 |
| ESH2 complément | 31 janvier au 18 février 2022 | 15 | 0 | 10 |
| ESM2 | 21 mars au 14 avril 2022 | 19 | 3 | 10 |
| ESM2 complément | 18 avril au 9 mai 2022 | 16 | 0 | 11 |
| ESU2 | 18 juillet au 9 août 2022 | 17 | 3 | 10 |
| ESH3 | 23 janvier au 13 février 2023 | 16 | 5 | 6 |
| ESM3 | 10 avril au 26 mai 2023 | 35 | 28 | 0 |
| ESM3 complément | 20 mars au 6 avril 2023 | 14 | 0 | 9 |
| ESU3 | 10 juillet au 1er septembre 2023 | 40 | 42 | 0 |
| ESZ3 | 18 septembre au 30 octobre 2023 | 31 | 21 | 5 |

ESZ3 se termine le 30 octobre avant la barre de 21 h UTC située pendant la pause. La poursuite au 31 octobre ferait entrer cette anomalie dans le parcours. Aucun fichier de marché n'a été modifié.

Les lundis ESH1 et ESM1 présentent des interruptions, dont les anciennes pauses de 16 h 15 New York, ou des bornes incompatibles. ESZ2 plafonne à cinq séances les 17–21 octobre et 28 novembre–2 décembre 2022, avec interruptions à la reprise des 24 octobre et 5 décembre. ESH4 atteint seulement les cinq séances du 18 au 22 décembre 2023 avant le 25 décembre. Aucun de ces quatre contrats ne fournit une semaine initiale suivie d'au moins une séance diagnostique admissible.

La sélection sur la continuité des données et des statuts peut exclure des séances particulières. Plusieurs blocs recouvrent des diagnostics antérieurs. Cette sélection historique ne permet pas de revendiquer une validation indépendante ou prospective.
