# Audit du calendrier et des lacunes ES 2021–2023

## Portée

Cet audit complète [la reconstruction](../../donnees/reconstruction-es-2021-2023.md) et conserve inchangés le [protocole](protocole-validation-ichimoku.md) et le témoin. Il ne certifie pas encore un calendrier annuel ni un backtest complet. Les statuts et transactions ci-dessous proviennent du même fournisseur que les bougies ; ils ne constituent pas une validation indépendante du flux de marché. Les documents CME servent de références externes pour les horaires identifiés.

## Sources et dépenses

Les 13 contrats ont fait l’objet de demandes de devis gratuites puis de téléchargements du schéma `status` GLBX.MDP3 sur les mêmes bornes que les bougies. Devis total : 0,000815093518 USD. Un échantillon de statut ESH1 déjà demandé séparément a été devisé à 0,000009089708 USD. Deux extraits `trades` ont été devisés à 0,000649631023 USD pour ESZ3 et 0,000410556793 USD pour ESH4. La somme de ces devis est environ 0,001884371042 USD ; la facturation définitive et le crédit imputé ne sont pas vérifiés. Les sources sont conservées dans data/, hors Git.

Le schéma de [statut Databento](https://databento.com/docs/schemas/status) distingue horodatage de l’événement et réception ; l’état de négociation est fourni au mieux des informations disponibles. Les lignes de minuit peuvent être des snapshots d’un état antérieur, et non de nouveaux événements. Une réception par le fournisseur n’est pas nécessairement une réception par notre stratégie.

L’audit indépendant a contrôlé 5 470 enregistrements, les identifiants, les bornes, l’ordre de réception et les empreintes des 13 fichiers ; 781 lignes de minuit sont des snapshots potentiels d’un événement antérieur. Le devis est dans data/manifests/databento/GLBX.MDP3/2021-2023/databento-ES-status-2021-2023-quotes.json, SHA-256 `cf643fd2cc0836370ff9c4497d0933e6b41468e70fc7e8d396ef558241831b59`.

## Interruptions courtes

Le rapprochement des 1 060 664 bougies normalisées recense 1 271 interruptions entre observations, y compris les 12 frontières de contrat et les fermetures habituelles. Il comprend 121 interruptions de 15 minutes, toutes avant le 28 juin 2021, cohérentes avec la pause alors prévue par [CME](https://www.cmegroup.com/notices/electronic-trading/2021/06/20210621.html), sans preuve individuelle de chaque cause.

Les 376 interruptions de moins de 15 minutes représentent 392 minutes sans bougie : 131 en 2021, 12 en 2022 et 249 en 2023. Pour chacune, le dernier statut reçu au début de la minute est `Trading` et aucun changement d’état n’a été reçu durant cette minute. Cela ne démontre ni l’absence de transaction, ni la complétude du flux, ni une disponibilité en temps réel pour QuantForge ; aucune de ces minutes n’est déclarée pause sur cette seule base.

Pour une minute particulière, ESH4 le 12 décembre 2023 de 04 h 21 à 04 h 22 UTC, l’extrait `trades` demandé entre 04 h 10 et 04 h 30 ne contient aucune transaction à cette minute, tant selon l’heure de réception que selon l’heure de l’événement. Les dernières et premières réceptions avoisinantes sont 04:20:42.754320884 et 04:22:05.240882662 UTC. Le statut antérieur indique `Trading` ; la ligne de minuit est un snapshot, pas une réouverture. Ce constat est limité au flux et à cet exemple : il ne prouve pas l’absence de changements des cotations ni ne permet de combler les autres lacunes. Extrait data/raw/databento/GLBX.MDP3/samples/databento-ESH4-trades-20231212-0410-0430.csv, SHA-256 `eb9ec26f54e2bc17a53553df9bd77b91d6d926e7b04b5103699ed773c99f7066`.

## Bougie à la frontière de fermeture

La bougie ESZ3 du 30 octobre 2023 à 21 h UTC, OHLC 4 185 points et volume 3 000, apparaît dans les deux séries. L’extrait `trades` contient une transaction correspondante : événement à 20:59:59.988752039 UTC, réception fournisseur à 21:00:00.005663717. Le statut de fermeture porte l’événement 21:00:00.000000000 et une réception à 21:00:00.007739659. Dans cet extrait, une seule transaction est reçue entre 21 h et 21 h 01 et aucune transaction n’a son événement dans cette minute.

La convention OHLCV de [Databento](https://databento.com/docs/schemas/ohlcv) fonde l’intervalle sur la réception de ses messages `trades` : elle explique ce placement pour l’exemple contrôlé. Cela ne prouve pas qu’une stratégie aurait pu exécuter un ordre pendant la pause, ni que les autres bougies hors séance ont la même origine. Ne pas déplacer ou supprimer silencieusement cette ligne : une éventuelle reconstruction par heure d’événement exige tous les trades nécessaires, des règles de réception et de disponibilité explicites et une nouvelle variante documentée. Extrait data/raw/databento/GLBX.MDP3/samples/databento-ESZ3-trades-20231030-2050-2110.csv, SHA-256 `e7dc6a2299576e1f889ac721c455a7ae1e0042836d65b7f410147c3b00622704`. Les deux exemples de transactions ont été vérifiés indépendamment.

## Séances réduites et continuité

Le [mémo CME de Good Friday 2023](https://www.cmegroup.com/tools-information/holiday-calendar/files/2023-good-friday-advisory.pdf) confirme une séance raccourcie des futures d’indices actions le 7 avril. Le statut ESM3 indique l’ouverture le 6 avril à 22 h et la fermeture le 7 avril à 13 h 15 UTC, cohérente avec l’horaire de 8 h 15 Chicago communiqué par [SIFMA](https://www.sifma.org/news/press-releases/sifma-recommends-an-early-market-close-on-april-7-in-the-u-s-in-observance-of-good-friday). Sur les 915 minutes de cette plage, 897 bougies sont présentes et 18 absentes. Le calendrier strict refuse la liquidation témoin à 20 h 40 UTC parce qu’elle est après la clôture ; écarter cette séance modifierait les pivots et l’initialisation ultérieurs. Aucun résultat n’est calculé sur une séance tronquée ou reconstituée artificiellement.

Le contrôle indépendant retrouve exactement les mêmes 897 timestamps dans les sources locale et Databento : les 18 minutes sont absentes des deux, sans cause établie. Le mode Ichimoku `CalendarV1`, alimenté par les deux séances observées et l’heure de liquidation du témoin, retourne le code 1 pour séance invalide. Un second essai purement technique place la liquidation à 12 h 55 UTC pour isoler le contrôle de couverture : il s’arrête avec le code 1 sur la première minute manquante, le 6 avril à 22 h 30 UTC. Aucun rapport de performance n’a été produit et cet essai ne fige pas une nouvelle règle. Les fichiers `data/good-friday-check*` et `data/prepare-good-friday-check.cjs` font partie des [diagnostics archivés](../../donnees/comparaison-databento-es.md#fichiers-des-diagnostics-ponctuels).

Le [calendrier CME Thanksgiving 2023](https://www.cmegroup.com/trading-hours/files/thanksgiving-day-2023.pdf) attribue à la date de transaction du 24 novembre une interruption à 12 h puis une reprise à 17 h Chicago le 23, et une clôture à 12 h 15 Chicago le 24. Ces plages montrent que la date de transaction et les interruptions doivent être représentées explicitement : un jour civil ou un simple bloc continu ne suffit pas. Le calendrier générique open source examiné donne 12 h pour certains lendemains de Thanksgiving ; il ne remplace donc pas une vérification CME.

## Décisions encore ouvertes

La [variante diagnostique](variante-seances-lacunes-ichimoku.md) prévoit une liquidation anticipée. Le délai est une convention de simulation. Le pivot doit continuer à prendre en compte toute la séance ouverte, y compris après liquidation.

Il reste à sourcer les exceptions CME de toute la période, définir la date de transaction et la connaissance des horaires, puis choisir et tester un traitement causal des minutes ouvertes sans bougie, des événements hors séance et des ordres en attente. L’audit ne transforme pas un statut « Trading » en bougie synthétique et ne classe pas une absence comme pause. Tant que ces points et les ambiguïtés d’exécution ne sont pas résolus, le moteur strict doit refuser le rejeu complet au lieu de produire une performance présentée comme vérifiée. L’année 2026 reste préservée.
