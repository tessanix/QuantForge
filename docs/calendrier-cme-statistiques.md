# Dates de transaction CME : deux échantillons de statistiques Databento

## But et portée

Deux extraits GLBX.MDP3 `statistics` ont été contrôlés sans utiliser 2026 : ESZ2 du 23 au 29 novembre 2022 et ESH4 du 24 au 28 décembre 2023, bornes UTC début inclus et fin exclue. Les deux devis ont donné 0,000104606152 et 0,000039413571 USD, soit 0,000144019723 USD au total ; la facturation définitive et l’utilisation du crédit ne sont pas vérifiées. Sources conservées dans data/databento-statistics-samples/, ignorées par Git. Ces données et les statuts proviennent du même fournisseur ; leur accord n’est pas un contrôle indépendant de la captation du flux.

La [documentation Databento GLBX.MDP3](https://databento.com/docs/datasets/glbx-mdp3) indique que CME publie le tag 5796 `TradingReferenceDate` pour les statistiques journalières et que Databento le normalise en `ts_ref`, à interpréter comme date sans lui appliquer une conversion de fuseau. Le champ n’est pas toujours renseigné : ne pas considérer une valeur vide comme une date. Les statistiques sont publiées à des heures variables, et plusieurs messages peuvent concerner une même date. Les heures de réception observées ci-dessous sont celles du fournisseur, pas la réception prouvée par la stratégie.

Le script data/audit-statistics-trading-date.cjs vérifie l’en-tête, rtype 24, identité, bornes, ordre de réception non décroissant et forme des dates renseignées ; il ne valide ni l’authenticité fournisseur, ni l’intégralité des messages. Rapport results/databento-statistics-trade-date-audit.json, SHA-256 `aa1febb9b2553edb43ee2267e1e2e08f0d3de570db5ae437768699e0a14edf02`. L’analyse recense 1 404 lignes ESZ2 et 529 ESH4 ; elle conserve chaque type de statistique sans additionner ni interpréter son prix comme performance.

## Thanksgiving 2022 : ESZ2

L’extrait ESZ2, instrument 206323, a pour SHA-256 `ea3cdab9dab691abbec8f6c9532592b445ce3264c3a586ffbe5b89d65b6a421a`. La première occurrence observée de `ts_ref=2022-11-25` est un fixing (`stat_type=10`) reçu le 25 novembre à 06:00:05.155488839 UTC. Le statut candidat indique une plage ouverte dès le 23 novembre à 23 h UTC, avec interruption le 24 novembre de 18 h à 23 h UTC puis clôture le 25 novembre à 18 h 15 UTC. Un règlement portant la même date a été reçu le 25 à 18:00:43.491837265 UTC. Ces statistiques corroborent une référence au 25 novembre dans la période mais, publiées après le début, ne prouvent pas à elles seules la date de tous les trades ni sa disponibilité au lancement de la séance.

La documentation secondaire DTN citée dans docs/calendrier-cme-sources-2022.md attribue au 25 novembre les deux plages ; ses heures concordent avec les statuts, mais sa mise à jour connue est postérieure. Les avis CME de clearing ne doivent pas être substitués aux heures de négociation. La date de publication des horaires CME spécifiques et leur réception effective par QuantForge restent à établir.

## Noël 2023 : ESH4

L’extrait ESH4, instrument 17077, a pour SHA-256 `34d06707459ede2521dfbd6b15d5a50e66569c6bd20822c2afc77889de89d323`. Un fixing `stat_type=10` avec `ts_ref=2023-12-26` est reçu le 26 décembre à 06:00:05.637563979 UTC. Les statuts ESH4 donnent ouverture le 25 décembre à 23 h UTC et clôture le 26 à 22 h UTC ; le calendrier CME indexé [Christmas Day 2023](https://www.cmegroup.com/trading-hours/files/christmas-day-2023.pdf) attribue à la date de transaction du 26 décembre la plage Equity ouverte à 17 h Chicago le 25 et fermée à 16 h Chicago le 26, soit 23 h–22 h UTC en hiver. Ce document était consultable via l’index de recherche, mais sa date de publication et sa réception effective ne sont pas établies.

Point de vigilance : des statistiques reçues le 24 décembre portent encore `ts_ref=2023-12-22`. La date de réception n’est donc pas nécessairement la date de transaction. Pour `ts_ref=2023-12-26`, la première occurrence de l’extrait est postérieure de plus de sept heures à l’ouverture ; elle peut servir à un rapprochement rétrospectif mais ne doit pas être rétrodatée pour prendre une décision au début de séance.

## Suite

Ces deux sondages démontrent l’intérêt de `statistics` pour recouper des dates fournies séparément par CME, pas une méthode complète de classification ex ante. L’absence de `ts_ref` ne prouve pas une fermeture ; les messages `stat_type` et les corrections doivent être conservés avec leur date de réception.

## Extension 2021–2023

Le [protocole de rapprochement](protocole-dates-cme-statistiques.md) a été figé avant acquisition de 13 extraits `statistics`, correspondant aux 13 contrats OHLCV, avec quatre jours supplémentaires après la fin de chaque extrait. Les sources sont dans data/databento-statistics-2021-2023/ et le rapport dans results/databento-statistics-2021-2023-audit.json. Le devis total est de 0,032836496829 USD ; la facturation définitive et l'utilisation du crédit ne sont pas vérifiées. Aucune donnée de 2026 n'a été acquise.

Sur 440 724 messages, 8 671 renseignent `ts_ref` et 432 053 ne le renseignent pas. Parmi 755 plages candidates issues des statuts, 753 contiennent des messages portant deux dates différentes et deux une seule date. Ce simple rapprochement temporel ne suffit donc pas à attribuer une date de transaction à une séance. En particulier, les deux plages à une seule date ne permettent pas de conclure à une fermeture. Une revue indépendante a confirmé les comptages ; elle ne vérifie ni l'authenticité ni l'exhaustivité du flux.

On observe aussi 341 messages dont `ts_event` est postérieur à `ts_recv`, dont deux avec `ts_ref` renseigné : ils sont conservés dans results/databento-statistics-clock-anomalies.json. L'analyse rapproche des réceptions fournisseur de plages calculées à partir des événements de statut, et les deux flux ont la même source. Aucun avis CME ni sa date de publication ne sont automatiquement validés ; la réception fournisseur ne prouve pas la disponibilité effective pour la stratégie. Ne pas attribuer automatiquement ces dates au calendrier ni les utiliser comme information connue à l'ouverture.
