# Comparaison ES locale et Databento

## État

L’échantillon ESH3 a été acquis et comparé à la série locale. Les droits propres au compte, la facturation définitive et le statut du contrat local restent à confirmer.

## Fichiers des diagnostics ponctuels

La commande ci-dessous compare directement la série locale et la partition brute sur une fenêtre UTC. Les petits extraits datés et les préparations des tests de raccord ont été archivés. Leurs chemins et empreintes d’origine sont conservés ici pour identifier les pièces.

Pour reproduire un ancien diagnostic, extraire uniquement ses fichiers depuis la sauvegarde locale `donnees-auditees.zip` dans une copie de travail séparée. Vérifier leurs SHA-256 dans `inventaire-avant.csv` avant tout emploi. Les chemins relatifs commencent par `data/`. Ne pas remplacer les données courantes. Les anciens scripts peuvent citer des protocoles déplacés ou des rapports intermédiaires absents. Préserver la version des pièces de preuve et décrire séparément toute nouvelle préparation.

## Périmètre ESH3

Dataset GLBX.MDP3, schéma ohlcv-1m, symbole brut ESH3, du 17 janvier 2023 à 23 h UTC inclus au 20 janvier 2023 à 22 h UTC exclu. Cette fenêtre correspond à l’extrait local archivé de janvier 2023. ESH3 est un contrat sélectionné pour comparaison et ne prouve pas l’échéance ou l’absence d’ajustement de la série locale.

Databento précise que ts_event est le début de l’intervalle et que la minute n’est pas publiée sans transaction. Des différences entre fournisseurs peuvent aussi provenir des conditions de transaction, corrections, horloges et méthodes d’agrégation. Voir https://databento.com/docs/schemas/ohlcv. Une minute présente d’un seul côté ne prouve pas à elle seule une perte de données. Le début de minute n’établit pas l’heure effective de publication de la barre complète.

## Coût et droits

tools/acquisition/Get-DatabentoQuote.ps1 demande uniquement metadata.get_cost pour le périmètre ci-dessus. Il lit DATABENTO_API_KEY depuis la variable de processus ou utilisateur et ne la journalise pas. La requête de métadonnées est annoncée gratuite par le fournisseur. Les bornes sont alignées sur dix minutes. Voir https://databento.com/docs/api-historical/basics/metered-pricing et https://databento.com/docs/api-historical.

Le téléchargement historique peut être facturé et les requêtes répétées peuvent entraîner de nouveaux coûts. L’offre de crédit annoncée n’établit ni l’éligibilité du compte ni le coût effectif. Les droits dépendent du jeu et de l’éditeur, notamment pour la conservation et le partage. Vérifier les conditions applicables dans le compte avant acquisition et publication. Voir https://databento.com/pricing/.

## Comparateur

La commande attend un export CSV Databento OHLCV minute en points (pretty_px=true), horodatages UTC lisibles (pretty_ts=true), symbol inclus et un seul instrument ESH3. Les paramètres d’export doivent être vérifiés : une échelle en nanounités ne peut pas toujours être détectée à partir des chiffres seuls.

    dotnet run --project src/QuantForge.Console -- compare-es-data data/raw/local/ES-2021-2023.csv data/raw/databento/GLBX.MDP3/2021-2023/ohlcv-1m/ESH3.csv ESH3 2023-01-17T23:00:00Z 2023-01-20T22:00:00Z

Le rapport compte les minutes communes, propres à chaque source, les écarts OHLCV, le maximum absolu et jusqu’à vingt exemples. Les bornes sont UTC, début inclus, fin exclue. Les doublons, rtype différent de 33, symbole ou instrument multiples, horodatage non UTC et absence de minute commune sont refusés. Aucun remplissage des absences n’est effectué. Les exportations, données et rapports restent dans data ou results, ignorés par Git.

La comparaison OHLCV ne vérifie ni la chronologie intraminute, ni la qualité complète, ni le contrat ou les éventuels ajustements de la source locale. Un futur rejeu comparatif devra documenter coûts, échéances, initialisation, disponibilités et hypothèses de calendrier et comparer décisions et transactions sur des périodes identiques. Préserver 2026.

## Vérification synthétique

Le comparateur a été testé sur des données fictives, dont une minute commune avec clôture et volume différents, une minute propre à chaque source, les bornes, doublons, symbole et type de barre. La commande console a été vérifiée sur une fixture locale synthétique. Le script de coût a été vérifié avec une réponse HTTP simulée. Cette vérification synthétique précédait l’acquisition réelle décrite ci-dessous.

## Résultat de la comparaison réelle

Le devis metadata.get_cost pour le compte est de 0,015114247799 USD. Un seul téléchargement timeseries.get_range a été effectué ; le montant finalement facturé et l’utilisation éventuelle du crédit promotionnel ne sont pas vérifiés. L’export brut ponctuel archivé est data/databento-ESH3-20230117-20.csv ; son SHA-256 est 6389367dc64d1ebe6ab52d706aec0432fe9e6478e2ee51aa5e1fa4436fa0cb27. L’extrait local archivé est data/ES-20230117-19-sample.csv, SHA-256 7e8181612f1981ed9871e7f4ac8fc58c6fe2bc67db7df5f7ca2e4297eaf5cab5.

Les 4 140 minutes sont communes aux deux sources ; aucune minute n’est propre à une source. Onze minutes diffèrent : une ouverture, trois clôtures et onze volumes ; aucun plus haut ni plus bas ne diffère. L’écart maximal est de 0,25 point pour les prix et de 11 contrats pour le volume. Ces résultats soutiennent la correspondance avec ESH3 et l’hypothèse UTC sur cet échantillon, sans prouver la composition ou les ajustements de l’ensemble de la série locale.

Pour le mode `Observed`, la conversion archivée `data/databento-ESH3-20230117-20-replay.csv` conserve les timestamps UTC de début de minute sans interpolation. L’échéance reste inconnue de ce mode même si la source Databento est ESH3. Le calendrier se déduit des observations. La convention intraminute et l’emploi des prix ES pour approximer des exécutions MES demeurent exploratoires en l’absence de données MES et de carnet. Trois séances ne valident pas la qualité du raccordement des années complètes.

Databento indique que les données historiques sont proposées à l’usage et que les restrictions de redistribution dépendent du fournisseur. Sa documentation générale précise que l’historique ne nécessite habituellement pas de licence supplémentaire, avec des exceptions notamment pour la redistribution. Cela ne confirme pas les droits individuels, la conservation après clôture du compte ni les usages commerciaux du compte ; vérifier les conditions GLBX.MDP3 et du compte avant tout partage ou usage dépassant cette recherche privée. Sources : https://databento.com/pricing/ et https://databento.com/blog/introduction-market-data-licensing.

## Échantillons autour de trois échéances

Neuf devis gratuits ont précédé neuf téléchargements : trois fenêtres initiales de huit jours avec les deux contrats bruts simultanés, puis deux jours supplémentaires du contrat suivant. La somme estimée est de 0,204549804330 USD ; la facturation finale et le crédit effectivement appliqué ne sont pas contrôlés ici. Aucun téléchargement répété n’a été effectué. Selon Databento, les crédits s’appliquent automatiquement avant facturation : https://databento.com/docs/faqs/usage-pricing-and-data-credits. Toutes les bornes ci-dessous sont UTC, début inclus et fin exclue. Source locale : data/raw/local/ES-2021-2023.csv, SHA-256 034f859cc56f31dc55cc1aa07941874268c3c098f4f3920da19ee19f6977e496.

| Fenêtre initiale UTC | Contrats simultanés | Changement observé dans la série locale | Complément du contrat suivant |
|---|---|---|---|
| 08/03/2021 00 h – 16/03/2021 00 h | ESH1, ESM1 | 15/03/2021 22 h | 16/03 00 h – 18/03 00 h |
| 06/06/2022 00 h – 14/06/2022 00 h | ESM2, ESU2 | 13/06/2022 22 h | 14/06 00 h – 16/06 00 h |
| 04/12/2023 00 h – 12/12/2023 00 h | ESZ3, ESH4 | 11/12/2023 23 h | 12/12 00 h – 14/12 00 h |

La sélection du contrat décrit une observation a posteriori, pas une règle d’exécution disponible en temps réel. Dans chaque cas, les dernières minutes observées avant la pause correspondent au contrat initial et les premières après la pause au suivant ; la transition pourrait théoriquement se situer dans la pause. La revue indépendante a vérifié la correspondance OHLC à la minute et les heures de bascule. La symbologie continue Databento propose plusieurs règles distinctes et ne démontre pas la convention du fichier local : https://databento.com/docs/conventions/symbology.

Pour quantifier les écarts, comparer le contrat initial jusqu’à la bascule, puis le suivant à partir de celle-ci et pendant le complément. Les totaux ci-dessous comptent une minute différente si au moins un champ OHLCV diffère, et ne remplissent aucune absence.

| Période | Minutes locales | Minutes communes | Minutes locales seules | Minutes communes avec différence OHLCV | Écart maximal de prix |
|---|---:|---:|---:|---:|---:|
| Mars 2021 | 10 980 | 10 980 | 0 | 21 | 2,25 points |
| Juin 2022 | 11 040 | 11 040 | 0 | 7 | 1 point |
| Décembre 2023 | 11 027 | 11 026 | 1 | 30 | 0,75 point |

Il n’y a aucune minute propre à Databento pour ces segments sélectionnés. La minute locale isolée du 11 décembre 2023 à 22 h UTC, volume 1, n’apparaît ni dans ESZ3 ni dans ESH4 ; elle est dans la pause entre les observations de contrats. Sa cause est inconnue. Les écarts ne sont pas tous d’un tick : le 8 mars 2021 à 14 h 32 UTC, le plus haut local dépasse de 2,25 points celui de Databento. Les différents modes d’agrégation, corrections et horaires peuvent contribuer aux divergences sans en établir la cause.

Les contrats suivants restent identiques ou très proches pendant les deux jours supplémentaires : 12 minutes OHLCV différentes sur 2 730 en mars 2021, aucune sur 2 760 en juin 2022 et 4 sur 2 755 en décembre 2023. Cette correspondance soutient une série proche des contrats bruts non ajustés sur les fenêtres étudiées, sans prouver l’absence d’ajustement ailleurs ni identifier la source ou la règle complète de roulement.

Les calculs OHLCV utilisent compare-es-data et une extraction locale sans interpolation ; un contrôle indépendant a comparé les deux contrats minute par minute. Aucun nouveau résultat de stratégie n’est revendiqué sur ces fenêtres : l’initialisation, le calendrier des séances et la réinitialisation des indicateurs au roulement doivent être contrôlés avant un rejeu comparatif interprétable. En particulier, la coupure fixe 22 h UTC du mode exploratoire ne représente pas correctement toutes les séances et saisons. Les données MES, la liquidité, les coûts de roulement et la chronologie intraminute restent non vérifiés.

Empreintes SHA-256 des exports Databento bruts. Les fichiers suffixés `-apres.csv` sont archivés. Les six autres contiennent des observations complémentaires et restent dans `data/raw/databento/GLBX.MDP3/samples/`.

| Fichier dans data | SHA-256 |
|---|---|
| databento-2021-03-ESH1.csv | 028449d0f0a538b06ffa6b319bbfeaf92b7e5fd3c3d79ae05e1a603deb577224 |
| databento-2021-03-ESM1.csv | 303b1fa979f374a1bb29625defba3c43842fb12e2093b1d6c797715729bb9633 |
| databento-2021-03-ESM1-apres.csv | 987d0ad0712d833da40587aed72e5278473784f7fbeb5d89f4c1b94788a6c798 |
| databento-2022-06-ESM2.csv | c2cc1ac21efc59d322f3e0c99c9d4ad00996c861e857a4cd8b32c0dd5d973265 |
| databento-2022-06-ESU2.csv | 535bdb2e36dd41344497b65dde5642e69872f56736f90b5c3a15578b7c9a84d7 |
| databento-2022-06-ESU2-apres.csv | 05221d868d4fc073f81561e410e9e9bc8756f887addb3c6906ba65ed5381cf70 |
| databento-2023-12-ESZ3.csv | f8bda31e64297e213d261091b1e6ee3e5b013a2575b060b6560d4fdea3a7fddc |
| databento-2023-12-ESH4.csv | 12bdb735b07aa4a56f0fefc19bb8e792bbeabbf4689e134396e3ad7ec465bba4 |
| databento-2023-12-ESH4-apres.csv | b159ab816c00fff155e37cde72a4603d2507442cc997af9fd89aa28f1b47b8fc |

## Rejeu comparatif avec échéances — juin 2022

La fenêtre inclut l’interruption du 10 juin à 12 h 30 UTC. Une concordance des bougies locales et fournisseur ne permet pas de confirmer une exécution pendant cette minute. Voir [l’audit des interruptions](lacunes-interruptions.md#audit-des-interruptions-intraminute--es-20212023).

Un diagnostic strict utilise six séances continues de 1 380 minutes : ouvertures UTC les 7, 8, 9, 12, 13 et 14 juin à 22 h, clôture le lendemain à 21 h, fin exclue. Les deux sources contiennent toutes les minutes de ces séances, sans interpolation. La liquidation reste fixée à 20 h 40 UTC par la configuration de la stratégie, et non déduite d’un délai constant avant la clôture. L’horaire est cohérent avec les horaires ES publiés par CME et avec sa notice de février 2022 : https://www.cmegroup.com/markets/equities/sp-500-and-nasdaq-100-futures.html et https://www.cmegroup.com/content/dam/cmegroup/notices/ser/2022/02/SER-8921.pdf. Le contrôle indépendant a aussi vérifié cinq de ces séances et la présence de leurs 1 380 minutes dans chaque source. Ce rapprochement ne certifie pas tous les événements historiques du calendrier.

Le manifeste utilise ESM2 jusqu’au 13 juin à 22 h UTC, puis ESU2. Le choix du raccord résulte d’une observation a posteriori des données locales : les champs knownAtUtc représentent une hypothèse contrefactuelle de disponibilité, pas une preuve que la sélection était connue à l’époque. Les indicateurs et la séance précédente de l’ancien contrat sont écartés au raccord ; le mode strict refuse une transition avec ordre ou position engagée. La première séance du nouveau contrat initialise les indicateurs et ne fournit pas de séance précédente du même contrat. Le moteur ne simule ni position reportée entre échéances, ni double exécution ni frais de roulement.

Pour comparer les deux CSV, conserver les mêmes hypothèses fictives de capital (50 000 USD), de risque (100 USD par opération), de marge MES (1 000 USD), de frais (1 USD aller-retour) et de glissement à la sortie (un tick de 1,25 USD). L’usage des prix ES comme approximation de MES ne caractérise ni le carnet ni la liquidité MES. L’absence d’ambiguïté détectée ne reconstitue pas la trajectoire intraminute.

Après restauration des fichiers de juin 2022, utiliser le [mode Calendar](../guides/campagnes.md#définition-commune) avec chaque CSV, `data/replay-2022-sessions.json` et `data/replay-2022-rolls.json`. Les fichiers se préparent à partir des exports bruts avec `data/prepare-replay-2022.cjs`. Vérifier les destinations avant toute extraction pour éviter de remplacer des fichiers existants.

Les tests synthétiques vérifient séparément la réinitialisation des indicateurs et le rejet d’une séance précédente de l’ancien contrat. La validation du calendrier historique exige un contrôle distinct.

| Artefact | SHA-256 |
|---|---|
| data/replay-2022-local.csv | 567dcc17a8b2414d9991ced6b0bf18a65d3524fcf8f30d410e5dbc347a981390 |
| data/replay-2022-databento.csv | 06fa09a546324369006ab25ef2628739fd513194e7a6ff1a143fb35e7086f870 |
| data/replay-2022-sessions.json | 2780aa3ec2c97d40d331f19edee64687816238cff50e9fffcc99aaae3aa19b99 |
| data/replay-2022-rolls.json | fc5ab9ca1226ea18b89272757cae0b7cb68e98d5400ac4fb309dcee04e1ca935 |
| configs/ichimoku/strategyProfiles/ichimoku-synthetic.json | 53f6d5749307a641b8d0a00a92d4013bc997ae9a95cfe118df6251c42618de91 |

La séance ES de mars 2021 comprenait une pause supplémentaire de 15 minutes, supprimée fin juin 2021 selon https://www.cmegroup.com/notices/electronic-trading/2021/06/20210621.html. Le calendrier a depuis été adapté pour représenter cette pause sans scinder le pivot de séance précédente, comme décrit ci-dessous. Les minutes manquantes et l’observation isolée dans la pause de décembre 2023 nécessitent un traitement explicite, sans remplissage artificiel.

## Séances avec pauses et rejeu de mars 2021

EsReplayCalendar accepte désormais des pauses internes explicites, chacune en UTC, début inclus et fin exclue, sans scinder la séance utilisée pour les pivots. Une pause invalide, une barre dans une pause, une liquidation pendant une pause ou une minute attendue manquante sont refusées. La reprise est signalée aux indicateurs ; les blocs partiels sont abandonnés et la continuité reprend sans création de données. Le format existant sans pauses reste compatible. Les tests couvrent notamment les pauses contiguës, leur fin exclue, le pivot complet et les entrées invalides ; une revue indépendante a vérifié l’implémentation.

Sept séances ont été comparées, 1 365 minutes chacune, sans minute manquante et sans barre pendant les pauses dans les deux sources. Pour les séances ouvertes les 8 à 11 mars 2021, l’ouverture est à 23 h UTC, la clôture le lendemain à 22 h et la pause à 21 h 15–21 h 30 UTC. Après le changement d’heure américain, les séances ouvertes les 14 à 16 mars commencent à 22 h UTC, ferment le lendemain à 21 h et la pause est à 20 h 15–20 h 30 UTC. Liquidation à 20 h 40 UTC selon la stratégie. Horaire de pause historique : https://www.cmegroup.com/market-regulation/rule-filings/2021/6/21-244R_1.pdf ; changement d’heure à Chicago : https://www.timeanddate.com/time/change/usa/chicago?year=2021. Contrôle indépendant des horaires et de la couverture.

Le raccord ESH1 vers ESM1 à la reprise du 15 mars à 22 h UTC est sélectionné a posteriori ; knownAtUtc est une hypothèse contrefactuelle, non une preuve de connaissance historique. Le mode strict réinitialise indicateurs et référence de séance au raccord et refuse tout engagement actif à ce moment. Les prix ES ne constituent qu’une approximation des prix MES. Aucun transfert de position ou frais de roulement n’est simulé. Les séances CME retenues pour les pivots diffèrent d’un regroupement fixe à 22 h UTC, en particulier avant le changement d’heure.

Les préparations archivées sont data/prepare-replay-2021.cjs, data/replay-2021-{local,databento}.csv, data/replay-2021-{sessions,rolls}.json. Le SHA-256 est respectivement 5094cdbd0e9bce0d28f266fea56a252932084b21da9230a2237eaf478f3c41af pour le CSV local, d7f3e6d7ef1f06dd55c6ce42f169b8632abbd79638b02cdb8e6f7aefbfdc8f42 pour Databento, fa7d4d256a7582c050657d4c69e1556a01b7bb461d3a662a4e8b5d2a5f831ec5 pour les séances et fcca7b4caf052556925ed023896bd262873f654298ad11284643bf512f86217d pour le manifeste.

## Décembre 2023 : fenêtres séparées

Une bougie locale isolée du 11 décembre à 22 h UTC, volume 1, se trouve dans la pause et manque aux deux contrats Databento. L’original est conservé ; son origine reste inconnue. Les séances des 10 et 11 décembre, encadrant le raccord, ont respectivement six et une minutes attendues absentes des deux sources. Les séances des 4 et 12 décembre ont également des lacunes communes. Databento ne publie pas de bougie OHLCV lorsqu’il n’y a pas de transaction ; une absence commune ne suffit ni à établir une fermeture ni à remplir les prix. Aucun de ces trous n’a été déclaré pause et aucun rejeu strict continu ne traverse le changement de contrat.

Pour étudier séparément les deux côtés, les trois séances complètes ouvertes les 5, 6 et 7 décembre à 23 h UTC ont été comparées sur ESZ3, puis les deux séances complètes ouvertes les 13 et 14 décembre à 23 h sur ESH4. Chaque fenêtre initialise séparément indicateurs et capital fictif ; elles ne constituent pas un portefeuille continu et leurs résultats ne doivent pas être additionnés comme un rejeu du roulement.

Le complément ESH4 du 14 décembre 00 h au 15 décembre 22 h UTC, fin exclue, a été téléchargé une seule fois après devis de 0,00985711813 USD ; la facturation définitive et le crédit imputé restent à vérifier. Son fichier brut archivé data/databento-2023-12-ESH4-post2.csv a pour SHA-256 7b05bb7658dd37f15bb09b8bf00b53ed02be9be0b748717a3a28f57ddd899b00. Préparations archivées data/prepare-replay-2023.cjs et data/replay-2023-{avant,apres}-*.
