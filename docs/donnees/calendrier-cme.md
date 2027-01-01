# Calendrier CME des futures ES · 2021–2023

Une date de transaction, une date de déclaration et une date de réception fournisseur peuvent différer. Pour chaque exception, établir les horaires, le contrat et la disponibilité de la source avant de modifier le calendrier. Les recoupements ci-dessous restent exploratoires. Sur 755 plages candidates, 753 contiennent des messages portant deux dates différentes. La statistique fournisseur ne permet donc pas une attribution automatique. Voir aussi [l’audit des séances](../protocoles/ichimoku/audit-calendrier-es-2021-2023.md).

[Recherche ciblée : dates CME et changement de séance ES](#recherche-ciblée--dates-cme-et-changement-de-séance-es) · [Dates CME : recoupements réglementaires complémentaires](#dates-cme--recoupements-réglementaires-complémentaires) · [Recoupement des exceptions CME ES — 2022](#recoupement-des-exceptions-cme-es--2022) · [Recoupement ciblé des exceptions CME 2021 et 2023](#recoupement-ciblé-des-exceptions-cme-2021-et-2023) · [Dates de transaction CME : deux échantillons de statistiques Databento](#dates-de-transaction-cme--deux-échantillons-de-statistiques-databento)

## Recherche ciblée : dates CME et changement de séance ES

### Portée du calendrier

Ce complément documente des sources de CME Group et quelques recoupements des données locales de statut. Il ne valide pas toutes les séances de 2021 à 2023 et ne prouve pas que le calendrier était effectivement disponible dans QuantForge avant chaque ouverture. Les heures de réception mentionnées sont celles de Databento, pas celles de la stratégie. Aucun historique de marché n'est ajouté à Git et aucune donnée de 2026 n'a été exploitée.

### Good Friday 2021 : date et clôture

L'[avis CME Clearing daté du 5 mars 2021](https://www.cmegroup.com/tools-information/holiday-calendar/files/2021-good-friday-advisory.pdf) indique que CME Globex et ClearPort transmettront les transactions avec une date de transaction du 2 avril et que les produits Equity bénéficient ce jour-là d'une séance abrégée, sans règlement quotidien Equity propre à cette date. Il constitue donc une source primaire pour l'existence de la date de transaction et de la séance abrégée. Il ne donne pas les bornes exactes de négociation ES et ne prouve pas individuellement le rattachement de chaque transaction.

Une [grille secondaire Paragon Global Markets](https://www.paragonglobalmarkets.com/wp-content/uploads/2021/03/PGM_Good-Friday-Trading-Schedule_2021.pdf) mentionne expressément ES et une clôture le 2 avril à 08:15 heure de Chicago, soit 13:15 UTC en heure d'été. Elle corrobore la clôture ESM1 issue des statuts, sans remplacer le calendrier Globex officiel spécifique : sa date de publication et sa réception effective ne sont pas établies. La grille qualifie l'ouverture de normale sans en détailler l'heure. Cela complète le constat précédent dans [le recoupement 2021–2023](#recoupement-ciblé-des-exceptions-cme-2021-et-2023), où la date de transaction était laissée ouverte ; l'horaire reste seulement corroboré par une source secondaire et le flux de statuts.

### Inventaire ciblé des preuves pour les jours fériés

| Période | Source et date de publication | Date de transaction et horaires effectivement attestés | Points non couverts |
| --- | --- | --- | --- |
| Good Friday 2021 | [CME Clearing, avis du 5 mars 2021](https://www.cmegroup.com/tools-information/holiday-calendar/files/2021-good-friday-advisory.pdf) | Date du 2 avril et séance Equity abrégée ; horaire 08:15 CT soutenu séparément par Paragon et statut ESM1. | Bornes exactes dans un tableau officiel Equity, réception par QuantForge. |
| Independence Day observé 2021 | [CME Clearing](https://www.cmegroup.com/tools-information/holiday-calendar/files/2021-4th-of-july-advisory.pdf), avis non daté dans le document consulté | Les transactions Globex ou ClearPort exécutées le lundi 5 juillet portent la date du mardi 6 juillet. | Le texte ne donne pas les bornes horaires ES ni l'affectation précise de l'ouverture du dimanche ; date de publication non établie. |
| Fêtes 2022 | Avis Clearing pour [Memorial](https://www.cmegroup.com/tools-information/holiday-calendar/files/2022-memorial-day-advisory.pdf), [Independence](https://www.cmegroup.com/tools-information/holiday-calendar/files/2022-4th-of-july-advisory.pdf), [Labor](https://www.cmegroup.com/tools-information/holiday-calendar/files/2022-labor-day-advisory.pdf) et [Thanksgiving](https://www.cmegroup.com/tools-information/holiday-calendar/files/2022-thanksgiving-advisory.pdf), sans date de publication établie ici | Identifient les jours fériés et le cycle de compensation. | Aucun des quatre avis consultés n'énonce la date de transaction Globex ni les bornes horaires Equity. Les tableaux AMP/DTN indiqués dans les recherches antérieures demeurent secondaires. |
| Good Friday 2023 | [Tableau officiel Globex](https://www.cmegroup.com/files/good-friday.pdf) ; publication non datée dans le document | Section Equities : ouverture le 6 avril à 17:00 CT, clôture le 7 à 08:15 CT, date de transaction 7 avril. Soit 6 avril 22:00–7 avril 13:15 UTC. | Le tableau est général par classe, renvoie aux horaires détaillés par produit et précise que les heures peuvent changer ; la publication et la réception ex ante ne sont pas établies. |
| Memorial et Noël 2023 | Tableaux officiels référencés dans les documents précédents : [Memorial](https://www.cmegroup.com/trading-hours/files/memorial-day-2023.pdf), [Noël](https://www.cmegroup.com/trading-hours/files/christmas-day-2023.pdf). | Les recherches précédentes avaient recensé respectivement la date de transaction du 30 mai et du 26 décembre avec plages Equity. | Ces deux URL ont répondu inaccessibles lors de cette recherche ; elles n'ont pas été relues ici. Dates de publication et réception ex ante non établies. |

Ces éléments ne complètent pas les autres fêtes ni les dates de transaction ordinaires des trois années. Une date de compensation le jour ouvré suivant ne doit pas être transformée implicitement en date de transaction.

### Suppression de la pause quotidienne à partir de juin 2021

L'[avis officiel CME du 21 juin 2021](https://www.cmegroup.com/notices/electronic-trading/2021/06/20210621.html) annonce, à compter du dimanche 27 juin pour la date de transaction du lundi 28 juin, la suppression d'une pause quotidienne de 15:15 à 15:30 heure de Chicago pour les instruments indiqués dans sa liste. Son [annexe officielle](https://www.cmegroup.com/content/dam/cmegroup/notices/electronic-trading/2021/06/cme-equity-index-futures-options.pdf) cite explicitement les futures E-mini S&P 500 `ES` et Micro E-mini S&P 500 `MES`. L'exclusion de l'avis pour le S&P 500 de multiplicateur 250 ne concerne pas automatiquement ces contrats E-mini et Micro E-mini. L'avis énonce pour les produits concernés une séance habituelle 17:00–16:00 CT avec une maintenance 16:00–17:00 CT, sous réserve des exceptions applicables.

Le statut local ESU1, instrument 1030, corrobore cette transition : le vendredi 25 juin, action 1 et état `N` à 20:15 UTC, suivis d'une action 7 et de l'état `Y` à 20:30 UTC ; le contrat rouvre le dimanche 27 juin à 22:00 UTC. Les événements d'arrêt et reprise du 25 ont été reçus respectivement à 20:15:00.002567966 et 20:30:00.004661931 UTC. Le lundi 28 juin, aucune transition à 20:15 ou 20:30 UTC ne figure dans le fichier de statut disponible. L'absence observée dépend de l'hypothèse de complétude du flux et ne démontre pas à elle seule une continuité de cotation ou d'exécution.

**Conséquence :** ne pas appliquer à tout 2021 une séance ordinaire ES dépourvue de pause de 15 minutes. Avant la transition, une pause déclarée doit être corroborée séance par séance et la règle financière doit encadrer les ordres et positions qui la traverseraient. Après cette transition, il faut toujours traiter les exceptions, interruptions et changements ultérieurs ; l'avis ne certifie pas à lui seul chaque séance.

### Sources générales et éléments non résolus

Le [guide CME FX 2023](https://www.cmegroup.com/trading/fx/files/fx-product-guide-2023-us.pdf) contient des dates de transaction et heures pour les produits FX, avec avertissement que les horaires de fêtes sont susceptibles de modification. Ce document est une piste de recherche, pas une preuve des horaires ou dates de transaction ES : certaines classes d'actifs suivent des régimes distincts. Il contient en outre une conversion UTC incohérente pour le 15 janvier (17:00 CT y figure à 22:00 UTC, au lieu de 23:00 UTC en hiver). Le même principe s'applique au guide FX 2022 déjà relevé dans [les sources 2022](#recoupement-des-exceptions-cme-es--2022).

À établir avant toute qualification complète : horaires officiels spécifiques Equity pour les autres fêtes ; date de transaction effectivement applicable à chaque plage, en particulier les fêtes et les pauses longues ; date de publication et hypothèse documentée de réception du calendrier avant son emploi ; rapprochement indépendant avec les statuts historiques, notamment pour l'horaire d'été et les limites de séance. Les statistiques `ts_ref` ne suffisent pas à résoudre automatiquement ces rattachements : voir [l'analyse des statistiques](#dates-de-transaction-cme--deux-échantillons-de-statistiques-databento). Les calendriers de compensation et les horaires FX ne remplacent pas les horaires Globex Equity. L'archive officielle 2021 signalée dans les recherches antérieures n'a pas été vérifiée.

## Dates CME : recoupements réglementaires complémentaires

### Portée des recoupements

Cette recherche complète [l'inventaire existant](#recherche-ciblée--dates-cme-et-changement-de-séance-es) sans modifier le candidat de séances. Les avis de surveillance documentent des obligations de déclaration et l'existence de dates de transaction ; ils ne constituent pas les horaires Globex ES, ni une preuve de réception effective d'un calendrier par QuantForge. Le calendrier complet 2021–2023 reste non vérifié.

### Horaires ordinaires ES en mars 2022

Une source réglementaire indépendante, le [Federal Register du 28 mars 2022, page 17360 note 7](https://www.govinfo.gov/content/pkg/FR-2022-03-28/pdf/2022-06383.pdf#page=2), rapporte pour les contrats E-mini S&P 500 les horaires affichés par CME : négociation du dimanche 17 h au vendredi 16 h, heure de Chicago, et maintenance quotidienne de 16 h à 17 h. Cela corrobore ponctuellement l'horaire ordinaire documenté dans l'avis CME de juin 2021. Cette note n'établit ni les exceptions fériées, ni la date de transaction d'une séance, ni la continuité d'un contrat jusqu'en 2023 ; elle ne permet pas de remplir automatiquement `ScheduleKnownAtUtc`.

### Good Friday : dates de transaction et déclarations

- L'[avis révisé CME Market Surveillance 2021](https://www.cmegroup.com/notices/market-regulation/2021/03/MSN01-14-21RHolidayProcessingLargeTrader2021.pdf) distingue la date de transaction du 2 avril pour les sociétés actives, et précise viser les sociétés actives sur des marchés FX et taux. Il corrobore l'existence de la date, sans définir les horaires ES ni remplacer l'avis Clearing qui cite la séance Equity abrégée. Il est marqué 14 janvier mais le texte indique une révision ; la date de publication effective de cette version révisée n'a pas été établie.
- L'[avis CME Market Surveillance du 13 décembre 2022 pour 2023](https://www.cmegroup.com/notices/market-regulation/2022/12/MSN12-13-22HolidayProcessingLargeTrader2023.pdf) distingue, pour Good Friday, les sociétés activement engagées, avec fichiers portant les dates des 6 et 7 avril, de celles non ouvertes pour négociation. Il confirme l'existence d'une date de transaction le 7 avril, en accord avec le tableau officiel Equity déjà trouvé. Il ne prouve pas l'heure exacte ou l'attribution de chaque transaction ES.
- L'[avis CME Market Surveillance du 28 décembre 2021 pour 2022](https://www.cmegroup.com/notices/market-regulation/2021/12/MSN12-28-21HolidayProcessingLargeTrader2022.pdf) traite Good Friday 2022 comme une date fériée dans les échéances de déclaration et ne donne pas une plage Equity. La fermeture ES observée en 2022 et la séance abrégée 2021/2023 ne doivent pas être généralisées à partir de ce seul tableau.

### Nouvel an 2022 : jours de déclaration

L'avis de surveillance 2022 cité ci-dessus indique que les dates de transaction du 31 décembre 2021 et du 3 janvier 2022 sont des jours ordinaires pour les obligations de déclaration de positions. Le candidat de statut local ESH2 présente les plages 30 décembre 23 h–31 décembre 22 h UTC et 2 janvier 23 h–3 janvier 22 h UTC. L'avis ne prouve toutefois pas à lui seul que chaque plage ES porte la date déduite de sa clôture ; il n'établit pas non plus les horaires propres à ES ni la réception effective des informations par la stratégie.

### Limites et prochaine recherche

Les tableaux officiels détaillés Equity des autres fêtes, leurs versions publiées avant négociation et l'attribution de chaque plage à sa date de transaction restent à retrouver. Des documents officiels concernant FX, produits agricoles, compensation ou déclaration de positions ne doivent pas être transposés automatiquement à ES. Une source secondaire présentant une copie alléguée d'un horaire CME et une extraction de texte mal ordonnée n'est pas considérée comme preuve du tableau original. Les statuts et statistiques fournisseur restent des recoupements rétrospectifs sous hypothèse de complétude, sans preuve autonome de disponibilité ex ante.

## Recoupement des exceptions CME ES — 2022

### Nature des preuves

Le tableau ci-dessous est une extraction rétrospective des statuts Databento GLBX.MDP3 des contrats ES retenus, selon `eventUtc`, avec début inclus et fin exclue. Les états sont indicatifs, et la réception fournisseur ne prouve pas une disponibilité ex ante pour QuantForge. Les lignes CME Clearing citées ci-dessous confirment les dates d’événements de compensation ; elles ne publient pas les heures Globex ES et ne prouvent pas à elles seules la date de transaction. Les liens AMP sont des sources secondaires indiquant reprendre CME, publiées avant les fériés ; leur lecture réelle par une stratégie n’est pas prouvée. Les fermetures et pauses sont à vérifier individuellement avant utilisation comme calendrier autorisé.

| Événement civil | Contrat observé | Ouverture UTC | Interruption interne UTC | Clôture UTC | Source secondaire de la plage |
|---|---|---|---|---|---|
| MLK 17/01 | ESH2 | 16/01 23 h | 17/01 18 h–23 h | 18/01 22 h | [AMP 14/01](https://www.ampfutures.com/news/holiday-trading-schedule-martin-luther-king-day-2022) |
| Presidents 21/02 | ESH2 | 20/02 23 h | 21/02 18 h–23 h | 22/02 22 h | [AMP 18/02](https://www.ampfutures.com/news/holiday-trading-schedule-presidents-day-2022) |
| Memorial 30/05 | ESM2 | 29/05 22 h | 30/05 17 h–22 h | 31/05 21 h | [AMP 24/05](https://www.ampfutures.com/news/holiday-trading-schedule-memorial-day-2022) |
| Juneteenth 20/06 | ESU2 | 19/06 22 h | 20/06 17 h–22 h ; une autre interruption d’environ 10 s le 21/06 à 03:12:03.923769473 UTC, `reason=3` | 21/06 21 h | [AMP 17/06](https://www.ampfutures.com/news/holiday-trading-schedule-juneteenth-2022) |
| Independence 04/07 | ESU2 | 03/07 22 h | 04/07 17 h–22 h | 05/07 21 h | [AMP 01/07](https://www.ampfutures.com/news/holiday-trading-schedule-independence-day-2022) |
| Labor 05/09 | ESU2 | 04/09 22 h | 05/09 17 h–22 h | 06/09 21 h | [AMP 02/09](https://www.ampfutures.com/news/holiday-trading-schedule-labor-day-2022) |
| Thanksgiving 24–25/11 | ESZ2 | 23/11 23 h | 24/11 18 h–23 h | 25/11 18 h 15 | [AMP 21/11](https://www.ampfutures.com/news/holiday-trading-schedule-thanksgiving-day-2022) ; [DTN, mise à jour 11/01/2023](https://iqhelp.dtn.com/thanksgiving-day-holiday-hours-2022/) |

En période d’heure d’été de Chicago, midi correspond à 17 h UTC et 17 h à 22 h UTC ; en hiver, midi correspond à 18 h UTC et 17 h à 23 h UTC. Les documents AMP emploient parfois « CST » en été : cette étiquette ne doit pas être interprétée comme UTC−6 sans contrôle du fuseau réel.

Pour Thanksgiving 2022, DTN indique explicitement une date de transaction du 25 novembre pour les produits Equity ouverts le 23 au soir et après la reprise du 24 au soir ; cette source secondaire a été mise à jour en janvier 2023 et ne prouve pas son contenu avant la négociation. CME Clearing confirme une compensation des transactions de la fête le jour ouvré suivant dans son [avis de Thanksgiving](https://www.cmegroup.com/tools-information/holiday-calendar/files/2022-thanksgiving-advisory.pdf), ce qui n’est pas la même chose qu’une preuve de date de transaction. La [liste CME des heures de settlement](https://www.cmegroup.com/tools-information/holiday-calendar/files/thanksgiving-holiday-settlement-times-2022.pdf) indique 12 h CT pour les produits Equity le 25 ; ce n’est pas l’heure de fermeture des transactions, donnée à 12 h 15 par DTN et le statut ESZ2.

### Fermetures et reprises observées

- Good Friday 2022 : le statut ESM2 indique une clôture le 14 avril à 21 h UTC et la reprise le 17 avril à 22 h UTC. L’[avis CME Clearing](https://www.cmegroup.com/tools-information/holiday-calendar/files/2022-good-friday-advisory.pdf) confirme la date fériée et les modalités de compensation, mais pas à lui seul ces deux heures de négociation. Le calendrier secondaire [CME Globex Equity](https://marketcalendars.com/markets/cme-globex-equity?year=2022) indique la fermeture du 15 avril ; sa règle de date de transaction doit être vérifiée séparément.
- Noël 2022 : aucune ouverture détectée le 25 décembre ; statut ESH3 de reprise le 26 décembre à 23 h UTC et clôture le 27 décembre à 22 h UTC. [AMP publié le 20 décembre](https://www.ampfutures.com/news/christmas-holiday-trading-schedule-2022) indique la fermeture le 25 et pendant la séance américaine du 26 puis une reprise le soir du 26. Source secondaire.
- Nouvel an 2023 : statut ESH3 de reprise le 2 janvier à 23 h UTC puis clôture le 3 janvier à 22 h UTC. Une preuve officielle ES de la date de transaction et de l’horaire réellement annoncé avant la séance reste à obtenir.

### Avis de clearing officiels 2022

- [Good Friday](https://www.cmegroup.com/tools-information/holiday-calendar/files/2022-good-friday-advisory.pdf)
- [Memorial Day](https://www.cmegroup.com/tools-information/holiday-calendar/files/2022-memorial-day-advisory.pdf)
- [Independence Day](https://www.cmegroup.com/tools-information/holiday-calendar/files/2022-4th-of-july-advisory.pdf)
- [Labor Day](https://www.cmegroup.com/tools-information/holiday-calendar/files/2022-labor-day-advisory.pdf)
- [Thanksgiving](https://www.cmegroup.com/tools-information/holiday-calendar/files/2022-thanksgiving-advisory.pdf)

Un [guide CME 2022 consacré aux produits FX](https://device.report/m/fb371dbd02dfa293ecdefb566a4fa0fbb829fb1069a72d1cfc125b5fe59543d3) liste des dates de transaction à titre de piste, mais ses règles FX ne sont pas automatiquement transposables à ES. Il comporte aussi une incohérence imprimée pour MLK : 17 h CT en janvier 2022 y est présenté comme 22 h UTC au lieu de 23 h. Ne pas automatiser ses conversions ou ses horaires ES.

L’archive CME [2021-holiday-calendars.zip](https://www.cmegroup.com/tools-information/holiday-calendar/files/2021-holiday-calendars.zip), référencée sur la page du fournisseur, a répondu HTTP 403 lors d’une requête HEAD ; son contenu n’a pas été vérifié. Les avis CME de clearing antérieurs ne suffisent donc pas à valider tous les horaires historiques. Le calendrier complet 2021–2023 reste candidat et aucune affirmation de couverture complète ou de `knownAt` généralisé n’est justifiée.

## Recoupement ciblé des exceptions CME 2021 et 2023

Ce contrôle ne certifie ni le calendrier annuel ni l'exhaustivité des flux. Les observations proviennent du candidat rétrospectif `data/tradingCalendars/cme/cme-sessions-status-candidate.json`, reconstruit avec les horodatages d'événement des statuts Databento GLBX.MDP3. Les horaires ci-dessous sont en UTC. Les états reçus historiquement ne constituent pas une preuve que le calendrier était connu avant l'ouverture de séance.

| Événement | Source indépendante | Observations de statut et comparaison |
| --- | --- | --- |
| Good Friday 2021 | [CME Clearing, avis du 5 mars 2021](https://www.cmegroup.com/tools-information/holiday-calendar/files/2021-good-friday-advisory.pdf), confirme la date et une séance Equity abrégée, sans permettre ici de confirmer l'heure exacte de clôture. | ESM1 ouvre le 1er avril à 22:00 et ferme le 2 avril à 13:15. Heure et date de transaction non vérifiées indépendamment dans ce contrôle. |
| Good Friday 2023 | [CME, horaires Good Friday](https://www.cmegroup.com/files/good-friday.pdf) : ouverture Equity le 6 avril à 17:00 heure de Chicago, clôture le 7 avril à 08:15, date de transaction du 7 avril. | ESM3 ouvre le 6 avril à 22:00 et ferme le 7 avril à 13:15, ce qui concorde après conversion CDT. La date de publication du document CME n'est pas établie ici. |
| Memorial Day 2023 | [CME, horaires Memorial Day](https://www.cmegroup.com/trading-hours/files/memorial-day-2023.pdf) : ouverture Equity le 28 mai à 17:00 heure de Chicago, pause le 29 mai de 12:00 à 17:00 et clôture le 30 mai à 16:00 ; date de transaction du 30 mai. | ESM3 ouvre le 28 mai à 22:00, s'interrompt le 29 mai de 17:00 à 22:00 et ferme le 30 mai à 21:00, ce qui concorde après conversion CDT. La date de publication du document CME n'est pas établie ici. |

Les horaires de compensation ne doivent pas être assimilés aux horaires de négociation. Les dates de transaction et disponibilités ex ante restent non établies en dehors des éléments explicitement mentionnés. En particulier, les pauses intraminutes, les bougies chevauchant les transitions, les minutes sans bougie et les autres exceptions exigent un contrôle séparé. Le ZIP CME historique 2021 a renvoyé HTTP 403 et n'a pas été contourné.

Complément ultérieur : l'avis CME Clearing du 5 mars 2021 indique la date de transaction du 2 avril pour Good Friday 2021 ; une source secondaire corrobore la clôture ES à 08:15 Chicago. L'avis CME du 21 juin 2021 documente aussi la suppression d'une pause quotidienne ES/MES à partir de la date de transaction du 28 juin. Voir [l'inventaire détaillé](#recherche-ciblée--dates-cme-et-changement-de-séance-es) pour les sources et les limites ; ces ajouts ne vérifient pas l'ensemble du calendrier.

## Dates de transaction CME : deux échantillons de statistiques Databento

### But et portée

Deux extraits GLBX.MDP3 `statistics` ont été contrôlés sans utiliser 2026 : ESZ2 du 23 au 29 novembre 2022 et ESH4 du 24 au 28 décembre 2023, bornes UTC début inclus et fin exclue. Les deux devis ont donné 0,000104606152 et 0,000039413571 USD, soit 0,000144019723 USD au total ; la facturation définitive et l’utilisation du crédit ne sont pas vérifiées. Sources conservées dans data/raw/databento/GLBX.MDP3/samples/statistics/, ignorées par Git. Ces données et les statuts proviennent du même fournisseur ; leur accord n’est pas un contrôle indépendant de la captation du flux.

La [documentation Databento GLBX.MDP3](https://databento.com/docs/datasets/glbx-mdp3) indique que CME publie le tag 5796 `TradingReferenceDate` pour les statistiques journalières et que Databento le normalise en `ts_ref`, à interpréter comme date sans lui appliquer une conversion de fuseau. Le champ n’est pas toujours renseigné : ne pas considérer une valeur vide comme une date. Les statistiques sont publiées à des heures variables, et plusieurs messages peuvent concerner une même date. Les heures de réception observées ci-dessous sont celles du fournisseur, pas la réception prouvée par la stratégie.

Le script tools/local/audit-statistics-trading-date.cjs vérifie l’en-tête, rtype 24, identité, bornes, ordre de réception non décroissant et forme des dates renseignées ; il ne valide ni l’authenticité fournisseur, ni l’intégralité des messages. L’analyse recense 1 404 lignes ESZ2 et 529 ESH4 ; elle conserve chaque type de statistique sans additionner ni interpréter son prix comme performance.

### Thanksgiving 2022 : ESZ2

L’extrait ESZ2, instrument 206323, a pour SHA-256 `ea3cdab9dab691abbec8f6c9532592b445ce3264c3a586ffbe5b89d65b6a421a`. La première occurrence observée de `ts_ref=2022-11-25` est un fixing (`stat_type=10`) reçu le 25 novembre à 06:00:05.155488839 UTC. Le statut candidat indique une plage ouverte dès le 23 novembre à 23 h UTC, avec interruption le 24 novembre de 18 h à 23 h UTC puis clôture le 25 novembre à 18 h 15 UTC. Un règlement portant la même date a été reçu le 25 à 18:00:43.491837265 UTC. Ces statistiques corroborent une référence au 25 novembre dans la période mais, publiées après le début, ne prouvent pas à elles seules la date de tous les trades ni sa disponibilité au lancement de la séance.

La documentation secondaire DTN citée dans la section sur les sources de 2022 attribue au 25 novembre les deux plages ; ses heures concordent avec les statuts, mais sa mise à jour connue est postérieure. Les avis CME de clearing ne doivent pas être substitués aux heures de négociation. La date de publication des horaires CME spécifiques et leur réception effective par QuantForge restent à établir.

### Noël 2023 : ESH4

L’extrait ESH4, instrument 17077, a pour SHA-256 `34d06707459ede2521dfbd6b15d5a50e66569c6bd20822c2afc77889de89d323`. Un fixing `stat_type=10` avec `ts_ref=2023-12-26` est reçu le 26 décembre à 06:00:05.637563979 UTC. Les statuts ESH4 donnent ouverture le 25 décembre à 23 h UTC et clôture le 26 à 22 h UTC ; le calendrier CME indexé [Christmas Day 2023](https://www.cmegroup.com/trading-hours/files/christmas-day-2023.pdf) attribue à la date de transaction du 26 décembre la plage Equity ouverte à 17 h Chicago le 25 et fermée à 16 h Chicago le 26, soit 23 h–22 h UTC en hiver. Ce document était consultable via l’index de recherche, mais sa date de publication et sa réception effective ne sont pas établies.

Point de vigilance : des statistiques reçues le 24 décembre portent encore `ts_ref=2023-12-22`. La date de réception n’est donc pas nécessairement la date de transaction. Pour `ts_ref=2023-12-26`, la première occurrence de l’extrait est postérieure de plus de sept heures à l’ouverture ; elle peut servir à un rapprochement rétrospectif mais ne doit pas être rétrodatée pour prendre une décision au début de séance.

### Suite

Ces deux sondages démontrent l’intérêt de `statistics` pour recouper des dates fournies séparément par CME, pas une méthode complète de classification ex ante. L’absence de `ts_ref` ne prouve pas une fermeture ; les messages `stat_type` et les corrections doivent être conservés avec leur date de réception.

### Extension 2021–2023

Le [protocole de rapprochement](../protocoles/donnees/protocole-dates-cme-statistiques.md) a été figé avant acquisition de 13 extraits `statistics`, correspondant aux 13 contrats OHLCV, avec quatre jours supplémentaires après la fin de chaque extrait. Les sources sont dans data/raw/databento/GLBX.MDP3/2021-2023/statistics/. Le devis total est de 0,032836496829 USD ; la facturation définitive et l'utilisation du crédit ne sont pas vérifiées. Aucune donnée de 2026 n'a été acquise.

Sur 440 724 messages, 8 671 renseignent `ts_ref` et 432 053 ne le renseignent pas. Parmi 755 plages candidates issues des statuts, 753 contiennent des messages portant deux dates différentes et deux une seule date. Ce simple rapprochement temporel ne suffit donc pas à attribuer une date de transaction à une séance. En particulier, les deux plages à une seule date ne permettent pas de conclure à une fermeture. Une revue indépendante a confirmé les comptages ; elle ne vérifie ni l'authenticité ni l'exhaustivité du flux.

On observe aussi 341 messages dont `ts_event` est postérieur à `ts_recv`, dont deux avec `ts_ref` renseigné. L'analyse rapproche des réceptions fournisseur de plages calculées à partir des événements de statut, et les deux flux ont la même source. Aucun avis CME ni sa date de publication ne sont automatiquement validés ; la réception fournisseur ne prouve pas la disponibilité effective pour la stratégie. Ne pas attribuer automatiquement ces dates au calendrier ni les utiliser comme information connue à l'ouverture.
