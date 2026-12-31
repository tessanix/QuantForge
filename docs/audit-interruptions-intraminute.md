# Audit des interruptions intraminute — ES 2021–2023

## Portée et statut

Cet audit complète [le suivi de la variante](suivi-variante-seances-lacunes.md). Le calendrier issu des statuts reste rétrospectif et non certifié ; les heures CME `ts_event`, la réception fournisseur `ts_recv` et la réception par la stratégie ne sont pas interchangeables. Les années 2021–2023 sont déjà observées et 2026 reste préservée. Aucun résultat de performance supplémentaire n’est revendiqué ici.

L’audit indicatif croise les bougies OHLCV agrégées sur `ts_recv` avec les interruptions de statut selon `ts_event`. Il identifie 61 bougies chevauchant des interruptions `reason=3` sur 51 dates UTC : 52 contiennent un début et une fin, cinq seulement un début et quatre seulement une fin ; certaines contiennent plusieurs interruptions. La classification change si l’on substitue directement `ts_recv` de statut à `ts_event` : les réceptions en millisecondes après les ouvertures habituelles créent alors de nombreux croisements supplémentaires. Ces comptages ne sont ni un calendrier validé, ni une liste d’erreurs de prix.

Exemple : le 13 juillet 2022 à 12 h 30 UTC, une bougie ESU2 s’étend sur 75,25 points et contient plusieurs transitions. Cette heure coïncide avec l’annonce CPI du [BLS](https://www.bls.gov/schedule/2022/07_sched_list.htm), sans que cela prouve la cause des interruptions. Supprimer systématiquement ces bougies pourrait retirer des mouvements importants. Les résultats locaux sont results/boundary-audit-61-detail.json et results/cme-status-candidate-coverage-v2.json.

## Effet sur les rejeux précédents

Un rapprochement indépendant avec le témoin local 2021–2023, dont les échéances restent inconnues, trouve au début de ces 61 minutes candidates **10 positions et 2 ordres en attente**, associés à 11 transactions distinctes. Les événements d’entrée et sortie des rapports sont horodatés à la disponibilité de la bougie ; ils ne permettent pas de placer les exécutions exactement par rapport à une interruption. Le fait que le moteur n’ait détecté que ses propres ambiguïtés OHLC ne vaut donc pas validation de ces exécutions. Rapport local results/intraminute-exposure-audit.json, SHA-256 `17eec3627272f096c7b1079dad154e33c557d76273770f5076f88a73542afab1`.

Les deux rejeux de juin 2022 sur six et dix séances comportent la même position ouverte pendant la bougie ESM2 du 10 juin à 12 h 30 UTC ; une sortie est datée 12 h 31. Leurs rapports restent inchangés pour traçabilité, mais leur concordance local/Databento et l’absence d’ambiguïté détectée ne valident pas cette exécution au regard du statut intraminute. Le diagnostic de mars 2021 ne contient aucune des 61 minutes candidates, sans que cela valide son calendrier entier ni ses fills.

## Extrait de transactions ESM2 du 10 juin 2022

La transaction simulée du rejeu de juin est vendeuse MES, entrée 4 014,75 points, cible théorique initiale 4 002,75 ; le moteur annonce un fill de sortie 4 003,00 après glissement et +57,75 USD nets hypothétiques. La première transaction **ES** à ou sous la cible dans l’extrait est survenue à 12:30:01.086922705 UTC et a été reçue par le fournisseur à 12:30:01.089508687. L’arrêt de marché a respectivement pour événement 12:30:01.897263831 et réception 12:30:01.905959048 ; la reprise `action=7` a été reçue à 12:30:06.924462882. Le premier franchissement observé précède donc l’arrêt selon les deux horloges.

Les 5 368 transactions reçues dans la minute totalisent 14 017 contrats et correspondent aux valeurs OHLCV de cette minute. Soixante-douze transactions à ou sous la cible ont un `ts_event` strictement antérieur à l’événement d’arrêt ; huit autres partagent son `ts_event` exact, sans ordre causal démontré. Cela rend la sortie compatible avec un franchissement ES avant l’arrêt ; cela ne prouve ni le remplissage MES, ni la priorité dans la file, ni la latence réelle, ni le gain. Extrait data/databento-ESM2-trades-20220610-1220-1240.csv, SHA-256 `62d319cd0ed1fe6f3b93dd4d04542bf7d2752df06d68dcd3ba872d7738d5976c`, devis 0,037913918495 USD ; facturation finale non vérifiée.

## Données complémentaires et traitement prudent

La [variante intraminute](variante-interruptions-intraminute.md) décrit une possibilité limitée et conditionnelle pour une interruption unique entièrement contenue dans une minute et un compte plat. Elle ne permet pas de trancher une suspension avec ordre ou position actif, une interruption qui franchit des minutes, plusieurs suspensions dans une bougie ou une barre hors séance. Aucun tri sur les résultats ne doit être utilisé pour choisir les dates d’une validation.

Pour examiner les 61 minutes, 54 fenêtres élargies et fusionnées ont été devisées gratuitement à 2,563942193984 USD en `trades` ou 3,205019026995 USD en `mbp-1` ; ces fenêtres n’ont pas été téléchargées. `mbp-1` décrit le meilleur carnet, pas le rang d’un ordre dans la file. Les fenêtres élargies ne garantissent pas la présence d’événements ou corrections arbitrairement tardifs. Un éventuel choix de schéma et ses limites doivent être fixés avant acquisition ou analyse supplémentaire.

Deux extraits `statistics` de Thanksgiving 2022 et Noël 2023 corroborent certaines dates de transaction après l’ouverture, sans établir leur connaissance ex ante ; voir [dates de transaction et statistiques](calendrier-cme-statistiques.md). Le calendrier annuel, les dates de transaction, les frontières et les règles d’exécution restent à vérifier avant un backtest complet.

## Garde conservateur et vérifications

La commande diagnostique refuse désormais les interruptions non programmées, les états inconnus ou contradictoires, et exige les événements de statut attendus aux ouvertures, fermetures et pauses déclarées. Une pause ne peut pas être franchie avec un ordre réservé ou une position ouverte. Les preuves de statut et le calendrier de roulement doivent désigner le même contrat pendant toute la séance. La vérification exploite le flux historique complet pour refuser une expérience avant son exécution : elle ne doit pas servir à sélectionner après coup les séances favorables.

À cette étape de l'audit, le contrôle de juin 2022 était refusé sur l'événement ESM2 du 10 juin à 12:30:01.897263831 UTC, reçu à 12:30:01.905959048 UTC, sans produire de rapport de performance. Le cas diagnostique de Good Friday 2023 passait avec 18 minutes manquantes déclarées, 17 réinitialisations et aucune transaction ; ses horaires connus d'avance restent une hypothèse de test. La variante permettant certaines interruptions à plat n'était pas encore implémentée ; son raccordement ultérieur est décrit ci-dessous et dans le suivi dédié.

Le statut d'ouverture peut être reçu après l'ouverture effective : sa réception avant la fin de la première minute ne prouve pas qu'un ordre aurait pu être exécuté au prix d'ouverture après cette réception. Le CSV de bougies normalisées ne porte pas lui-même l'échéance ; son rattachement exige un contrôle des fichiers et manifestes, ajouté ci-dessous. Les dates de transaction et horaires CME ne sont pas tous établis indépendamment. Il serait donc trompeur de relancer maintenant les trois années comme un historique complet validé ; le témoin et les anciens rapports sont conservés avec leurs réserves.

## Travaux suivants : preuve locale et classificateur

Un lecteur de provenance spécialisé relie désormais les lignes du CSV de rejeu aux partitions brutes et normalisées, au manifeste de chaque échéance et à l'identifiant déclaré par le manifeste de statut. Le chemin de rejeu avec provenance vérifie également le fichier de statut ; voir [format des données](format-donnees-backtest.md). Ce contrôle ne prouve ni l'authenticité ni l'exhaustivité des flux et ne vérifie pas à lui seul les dates CME.

Le contrôle de 13 800 bougies de juin 2022 est conservé dans results/provenance-juin-2022-v1.json, SHA-256 `97be5ac058fe8a232fbacab926f2cfaa6fcfa248e936ed59ceb369ed21f19e17`. Le rejeu diagnostique Good Friday avec provenance, 2 277 bougies et aucune transaction, est dans results/provenance-good-friday-2023-v1.json, SHA-256 `aca3f1bfdc15d4ea0bb4c21aed0bff66c78ada890c97cb2a30812fd2a4ec3022`. Les rapports précédents ne sont pas modifiés. Le diagnostic de juin avec provenance s'arrête sur l'interruption du 10 juin sans rapport de performance.

Un classificateur synthétique séparé vérifie une interruption unique et résolue, avec transitions et deux horloges à la nanoseconde. Il refuse les frontières, les retards et les ordres d'événements incertains. Il n'est pas raccordé au rejeu : l'orchestration doit encore vérifier les preuves de statut, fournir les transitions complètes et refuser une position ou un ordre avant le traitement de la minute. Par prudence il exige un ordre strict entre événements et réceptions ; ainsi le cas ESM2 du 10 juin 2022 est refusé lorsque les actions 6 et 7 partagent le même `ts_event`, même si leurs réceptions sont ordonnées. Un test synthétique réussi ne prouve aucun remplissage.

L'[inventaire des dates CME](dates-cme-recherche.md) complète notamment Good Friday 2021 et documente la suppression, à partir de la séance du 28 juin 2021, de la pause quotidienne de 15:15 à 15:30 heure de Chicago pour ES et MES. Il ne couvre pas toutes les exceptions et dates de transaction.

Depuis cet état, le classificateur a été raccordé dans une commande diagnostique distincte, avec vérification des preuves, de la présence des bougies et de l'absence d'engagement. Les essais, refus et limites actuels sont décrits dans [le suivi du raccordement](suivi-interruptions-resolues.md). Les commandes antérieures et les témoins restent distincts.
