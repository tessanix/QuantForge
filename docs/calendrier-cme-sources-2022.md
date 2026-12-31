# Recoupement des exceptions CME ES — 2022

## Nature des preuves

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

## Fermetures et reprises observées

- Good Friday 2022 : le statut ESM2 indique une clôture le 14 avril à 21 h UTC et la reprise le 17 avril à 22 h UTC. L’[avis CME Clearing](https://www.cmegroup.com/tools-information/holiday-calendar/files/2022-good-friday-advisory.pdf) confirme la date fériée et les modalités de compensation, mais pas à lui seul ces deux heures de négociation. Le calendrier secondaire [CME Globex Equity](https://marketcalendars.com/markets/cme-globex-equity?year=2022) indique la fermeture du 15 avril ; sa règle de date de transaction doit être vérifiée séparément.
- Noël 2022 : aucune ouverture détectée le 25 décembre ; statut ESH3 de reprise le 26 décembre à 23 h UTC et clôture le 27 décembre à 22 h UTC. [AMP publié le 20 décembre](https://www.ampfutures.com/news/christmas-holiday-trading-schedule-2022) indique la fermeture le 25 et pendant la séance américaine du 26 puis une reprise le soir du 26. Source secondaire.
- Nouvel an 2023 : statut ESH3 de reprise le 2 janvier à 23 h UTC puis clôture le 3 janvier à 22 h UTC. Une preuve officielle ES de la date de transaction et de l’horaire réellement annoncé avant la séance reste à obtenir.

## Avis de clearing officiels 2022

- [Good Friday](https://www.cmegroup.com/tools-information/holiday-calendar/files/2022-good-friday-advisory.pdf)
- [Memorial Day](https://www.cmegroup.com/tools-information/holiday-calendar/files/2022-memorial-day-advisory.pdf)
- [Independence Day](https://www.cmegroup.com/tools-information/holiday-calendar/files/2022-4th-of-july-advisory.pdf)
- [Labor Day](https://www.cmegroup.com/tools-information/holiday-calendar/files/2022-labor-day-advisory.pdf)
- [Thanksgiving](https://www.cmegroup.com/tools-information/holiday-calendar/files/2022-thanksgiving-advisory.pdf)

Un [guide CME 2022 consacré aux produits FX](https://device.report/m/fb371dbd02dfa293ecdefb566a4fa0fbb829fb1069a72d1cfc125b5fe59543d3) liste des dates de transaction à titre de piste, mais ses règles FX ne sont pas automatiquement transposables à ES. Il comporte aussi une incohérence imprimée pour MLK : 17 h CT en janvier 2022 y est présenté comme 22 h UTC au lieu de 23 h. Ne pas automatiser ses conversions ou ses horaires ES.

L’archive CME [2021-holiday-calendars.zip](https://www.cmegroup.com/tools-information/holiday-calendar/files/2021-holiday-calendars.zip), référencée sur la page du fournisseur, a répondu HTTP 403 lors d’une requête HEAD ; son contenu n’a pas été vérifié. Les avis CME de clearing antérieurs ne suffisent donc pas à valider tous les horaires historiques. Le calendrier complet 2021–2023 reste candidat et aucune affirmation de couverture complète ou de `knownAt` généralisé n’est justifiée.
