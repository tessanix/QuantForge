# Proposition diagnostique — liquidations dans les blocs fériés

## Statut et limites

Proposition à discuter et tester, sans changer les protocoles et témoins figés. Elle distingue le calendrier candidat rétrospectif des horaires effectivement connus au moment des décisions. Aucune valeur `knownAtUtc` ou date de transaction n'est inventée. L'historique 2021–2023 a déjà été observé ; cette proposition ne constitue ni une validation hors échantillon ni une recommandation de stratégie. Aucun backtest complet n'a été exécuté pour cette proposition.

L'inventaire local non exécutable results/calendar-workaround-inventory-v1.json est produit à partir de data/cme-sessions-status-candidate.json et results/cme-status-candidate-coverage-v2.json, dont il conserve les SHA-256. Il distingue les pauses dont le statut indique `reason=1` des interruptions non programmées ; ces dernières ne deviennent pas des pauses planifiées. Les horloges de statut et de bougie diffèrent et leur couverture complète reste une hypothèse. Les flags par séance peuvent se recouper.

Dans 755 séances candidates, 50 comportent une interruption non programmée, 151 au moins une minute ouverte sans bougie candidate, et 20 durent plus de 24 heures et se heurtent au refus actuel de liquidation quotidienne multiple. Un statut indéterminé et une bougie candidate hors intervalle subsistent. Les 755 dates de transaction et disponibilités ex ante ne sont pas toutes établies. Ces catégories ne doivent pas servir à écarter après coup les séances dont les résultats déplaisent.

## Vingt blocs longs observés

Les 20 blocs sont couverts temporellement par les partitions brutes/normalisées de leurs échéances, sous réserve d'authenticité et de complétude. Dans chacun, le premier 20:40 UTC tombe pendant la longue pause candidate ; aucune exécution n'y est possible sur cette seule base. Dix-sept blocs ont ensuite une barre à 20:40 UTC ; les trois Thanksgiving ferment à 18:15 UTC et la règle hypothétique de fermeture moins 20 minutes désigne 17:55. Les deux colonnes de liquidation ci-dessous sont des **candidats de début de bougie**, non des ordres et non une preuve d'exécution. Les 40 bougies correspondantes sont présentes dans les partitions ; cela ne prouve ni disponibilité réelle ni exécution. Le premier candidat est 20 minutes avant le début de la pause longue et le second est le plus tôt de 20:40 UTC ou de la clôture moins 20 minutes.

| Échéance | Ouverture UTC | Pause longue UTC | Candidats de liquidation UTC |
| --- | --- | --- | --- |
| ESH1 | 2021-01-17 23:00 | 2021-01-18 18:00–23:00 | 18 janvier 17:40 ; 19 janvier 20:40 |
| ESH1 | 2021-02-14 23:00 | 2021-02-15 18:00–23:00 | 15 février 17:40 ; 16 février 20:40 |
| ESM1 | 2021-05-30 22:00 | 2021-05-31 17:00–22:00 | 31 mai 16:40 ; 1er juin 20:40 |
| ESU1 | 2021-07-04 22:00 | 2021-07-05 17:00–22:00 | 5 juillet 16:40 ; 6 juillet 20:40 |
| ESU1 | 2021-09-05 22:00 | 2021-09-06 17:00–22:00 | 6 septembre 16:40 ; 7 septembre 20:40 |
| ESZ1 | 2021-11-24 23:00 | 2021-11-25 18:00–23:00 | 25 novembre 17:40 ; 26 novembre 17:55 |
| ESH2 | 2022-01-16 23:00 | 2022-01-17 18:00–23:00 | 17 janvier 17:40 ; 18 janvier 20:40 |
| ESH2 | 2022-02-20 23:00 | 2022-02-21 18:00–23:00 | 21 février 17:40 ; 22 février 20:40 |
| ESM2 | 2022-05-29 22:00 | 2022-05-30 17:00–22:00 | 30 mai 16:40 ; 31 mai 20:40 |
| ESU2 | 2022-06-19 22:00 | 2022-06-20 17:00–22:00 | 20 juin 16:40 ; 21 juin 20:40 |
| ESU2 | 2022-07-03 22:00 | 2022-07-04 17:00–22:00 | 4 juillet 16:40 ; 5 juillet 20:40 |
| ESU2 | 2022-09-04 22:00 | 2022-09-05 17:00–22:00 | 5 septembre 16:40 ; 6 septembre 20:40 |
| ESZ2 | 2022-11-23 23:00 | 2022-11-24 18:00–23:00 | 24 novembre 17:40 ; 25 novembre 17:55 |
| ESH3 | 2023-01-15 23:00 | 2023-01-16 18:00–23:00 | 16 janvier 17:40 ; 17 janvier 20:40 |
| ESH3 | 2023-02-19 23:00 | 2023-02-20 18:00–23:00 | 20 février 17:40 ; 21 février 20:40 |
| ESM3 | 2023-05-28 22:00 | 2023-05-29 17:00–22:00 | 29 mai 16:40 ; 30 mai 20:40 |
| ESU3 | 2023-06-18 22:00 | 2023-06-19 17:00–22:00 | 19 juin 16:40 ; 20 juin 20:40 |
| ESU3 | 2023-07-03 22:00 | 2023-07-04 17:00–22:00 | 4 juillet 16:40 ; 5 juillet 20:40 |
| ESU3 | 2023-09-03 22:00 | 2023-09-04 17:00–22:00 | 4 septembre 16:40 ; 5 septembre 20:40 |
| ESZ3 | 2023-11-22 23:00 | 2023-11-23 18:00–23:00 | 23 novembre 17:40 ; 24 novembre 17:55 |

Les trois premiers blocs comportent aussi une pause quotidienne de 15 minutes après la reprise de la pause longue. Le garde impose déjà le compte plat avant toute pause : une solution traitant uniquement les pauses longues ne résout pas ces trois cas, ni les autres pauses de 2021.

## Contrat proposé, à figer avant expérimentation

1. Une seule séance et un seul pivot couvrent toutes ses plages ouvertes et pauses déclarées. Ne pas couper la séance à minuit, à une pause ou à une liquidation ; la mise à jour du pivot attend la clôture de la séance entière. Les dates de transaction restent distinctes des dates UTC et ne sont pas inventées.
2. Pour **chaque** pause programmée et pour la clôture, construire à partir d'un calendrier fourni une échéance de mise à plat au plus tôt de la liquidation habituelle applicable et de la frontière moins 20 minutes. Les fins de pause déclenchent un nouveau segment d'autorisation, pas une nouvelle séance. Définir explicitement l'arbitrage et supprimer les doublons si plusieurs échéances coïncident ; refuser tout chevauchement ou segment trop court plutôt que déplacer une borne.
3. La règle utilisée doit être disponible avant sa première influence sur une décision. Une source et sa disponibilité historique doivent être établies ; sinon un test synthétique peut déclarer une hypothèse préalable, et un rejeu historique éventuel doit être étiqueté **contrefactuel avec calendrier rétrospectif**, avec fuite potentielle et sans qualification de performance historique. Un `knownAtUtc` contrefactuel ne doit jamais être présenté comme un fait vérifié.
4. Au début de la bougie de liquidation, suspendre toute nouvelle entrée et annuler explicitement les ordres d'entrée en attente ; conserver les protections tant que la position existe. Si position ouverte, appliquer les priorités d'exécution déjà définies puis liquider selon les coûts, ticks et glissements du scénario ; la bougie n'est disponible qu'à sa fin. Les prix hypothétiques ne prouvent pas un fill et la bougie doit finir avant la frontière. Refuser si le compte n'est pas plat au début de la pause, si les annulations ne peuvent être représentées, si la barre est absente, interrompue, ambiguë, hors séance ou non couverte par l'échéance.
5. Après la reprise, exiger un statut Trading effectivement reçu et les contrôles de disponibilité de la bougie avant de réautoriser une nouvelle décision. Ne pas réactiver une entrée avant la réception supposée ou vérifiée. Suivre séparément la limite quotidienne de risque, qui dépend de la date de transaction : en présence d'un contrôle de risque journalier dont la date n'est pas établie, refuser plutôt que déduire une date de la clôture UTC.
6. Journaux distincts pour chaque échéance, annulation et sortie, avec instant de décision, disponibilité, contrat, source, hypothèses de frais USD/contrat et glissement en ticks. Une erreur interrompt le rejeu complet ; ni sélection par performance ni réinitialisation de capital après une pause. Cette variante change les heures de sortie et les opportunités d'entrée : elle ne reproduit pas le témoin et impose sa propre version et son propre manifeste.

Cette liste précise une piste ; son détail métier, notamment le début de suspension des entrées et les exécutions au contact des protections, doit être fixé et revu avant toute performance. Le moteur actuel ne met pas encore en œuvre plusieurs liquidations par séance.

## Préflight chronologique initial 2021

Un préflight statique, sans rejeu de stratégie et sans résultat financier, examine le début de la première séance candidate ESH1 ouverte le 3 janvier à 23:00 UTC. Il laisse `scheduleKnownAtUtc` et `tradeDate` à `null` : le premier refus structurel demeure l'absence de preuve que les horaires étaient connus avant leur utilisation. La vérification a rapproché les empreintes des fichiers de bougies et de statut de leurs manifestes, puis contrôlé les minutes dans l'ordre depuis l'ouverture candidate.

La première minute candidate ouverte sans bougie est le 4 janvier 2021 à 04:32 UTC ; les bougies de 04:31 et 04:33 existent. Le dernier statut disponible avant cette minute est `7/Y`, reçu à 00:00 UTC, avec événement d'ouverture à 23:00 la veille. Cela ne démontre ni l'absence de transactions ni la complétude du flux, et ne permet pas de dire si la stratégie aurait eu un ordre ou une position. Le résultat est conservé dans results/preflight-causal-2021-init-v1.json, SHA-256 `d72a9b723fc035f61a723a51e3929942e728ef1d5a90f5e4871c1b0c8cd1aa8a` ; les empreintes des entrées y figurent. Le statut de ce contrôle est descriptif : il ne remplace pas un rejeu causal ni une vérification du calendrier.

## Tests nécessaires avant usage historique

- Séance ordinaire ; une pause longue ; pause longue puis courte ; Thanksgiving avec clôture avancée ; dates et heures d'été/hiver, et aucun pivot généré à la pause.
- Ordre en attente, position ouverte, position plate ; annulation avant observation ; priorité stop/objectif, coût et glissement ; refus si pas de prix, de statut, d'échéance ou si la bougie de liquidation arrive à la frontière.
- Calendrier connu avant la décision, reçu trop tard et contrefactuel explicitement marqué ; aucun usage anticipé d'un statut de reprise ; interdiction des nouveaux ordres entre mise à plat et reprise attestée.
- Dates de transaction distinctes de UTC, changement d'échéance, lacune, suspension ou reprise tardive ; refus sans résultat partiel et journal reproductible. Les plafonds de risque journaliers/hebdomadaires ne doivent pas être réinitialisés à tort.
- Comparaison du témoin inchangé et vérification de l'absence de fuite avec rejouage des décisions jusqu'à chaque disponibilité ; revue indépendante et tests de régression.
