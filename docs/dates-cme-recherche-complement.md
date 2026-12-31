# Dates CME : recoupements réglementaires complémentaires

## Portée

Cette recherche complète [l'inventaire existant](dates-cme-recherche.md) sans modifier le candidat de séances. Les avis de surveillance documentent des obligations de déclaration et l'existence de dates de transaction ; ils ne constituent pas les horaires Globex ES, ni une preuve de réception effective d'un calendrier par QuantForge. Le calendrier complet 2021–2023 reste non vérifié.

## Horaires ordinaires ES en mars 2022

Une source réglementaire indépendante, le [Federal Register du 28 mars 2022, page 17360 note 7](https://www.govinfo.gov/content/pkg/FR-2022-03-28/pdf/2022-06383.pdf#page=2), rapporte pour les contrats E-mini S&P 500 les horaires affichés par CME : négociation du dimanche 17 h au vendredi 16 h, heure de Chicago, et maintenance quotidienne de 16 h à 17 h. Cela corrobore ponctuellement l'horaire ordinaire documenté dans l'avis CME de juin 2021. Cette note n'établit ni les exceptions fériées, ni la date de transaction d'une séance, ni la continuité d'un contrat jusqu'en 2023 ; elle ne permet pas de remplir automatiquement `ScheduleKnownAtUtc`.

## Good Friday : dates de transaction et déclarations

- L'[avis révisé CME Market Surveillance 2021](https://www.cmegroup.com/notices/market-regulation/2021/03/MSN01-14-21RHolidayProcessingLargeTrader2021.pdf) distingue la date de transaction du 2 avril pour les sociétés actives, et précise viser les sociétés actives sur des marchés FX et taux. Il corrobore l'existence de la date, sans définir les horaires ES ni remplacer l'avis Clearing qui cite la séance Equity abrégée. Il est marqué 14 janvier mais le texte indique une révision ; la date de publication effective de cette version révisée n'a pas été établie.
- L'[avis CME Market Surveillance du 13 décembre 2022 pour 2023](https://www.cmegroup.com/notices/market-regulation/2022/12/MSN12-13-22HolidayProcessingLargeTrader2023.pdf) distingue, pour Good Friday, les sociétés activement engagées, avec fichiers portant les dates des 6 et 7 avril, de celles non ouvertes pour négociation. Il confirme l'existence d'une date de transaction le 7 avril, en accord avec le tableau officiel Equity déjà trouvé. Il ne prouve pas l'heure exacte ou l'attribution de chaque transaction ES.
- L'[avis CME Market Surveillance du 28 décembre 2021 pour 2022](https://www.cmegroup.com/notices/market-regulation/2021/12/MSN12-28-21HolidayProcessingLargeTrader2022.pdf) traite Good Friday 2022 comme une date fériée dans les échéances de déclaration et ne donne pas une plage Equity. La fermeture ES observée en 2022 et la séance abrégée 2021/2023 ne doivent pas être généralisées à partir de ce seul tableau.

## Nouvel an 2022 : jours de déclaration

L'avis de surveillance 2022 cité ci-dessus indique que les dates de transaction du 31 décembre 2021 et du 3 janvier 2022 sont des jours ordinaires pour les obligations de déclaration de positions. Le candidat de statut local ESH2 présente les plages 30 décembre 23 h–31 décembre 22 h UTC et 2 janvier 23 h–3 janvier 22 h UTC. L'avis ne prouve toutefois pas à lui seul que chaque plage ES porte la date déduite de sa clôture ; il n'établit pas non plus les horaires propres à ES ni la réception effective des informations par la stratégie.

## Limites et prochaine recherche

Les tableaux officiels détaillés Equity des autres fêtes, leurs versions publiées avant négociation et l'attribution de chaque plage à sa date de transaction restent à retrouver. Des documents officiels concernant FX, produits agricoles, compensation ou déclaration de positions ne doivent pas être transposés automatiquement à ES. Une source secondaire présentant une copie alléguée d'un horaire CME et une extraction de texte mal ordonnée n'est pas considérée comme preuve du tableau original. Les statuts et statistiques fournisseur restent des recoupements rétrospectifs sous hypothèse de complétude, sans preuve autonome de disponibilité ex ante.
