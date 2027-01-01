# Minutes manquantes et interruptions sur ES

Distinguer une pause prévue, une minute sans bougie et un changement de statut pendant une minute observée. Le contrôle dépend du mode de rejeu et de la présence d’un engagement. Ne pas inventer de prix ni de pause pour compléter une série. Consulter la [règle ICT](../protocoles/ict/regle-lacunes-calendriers.md) séparément des diagnostics Ichimoku.

[Variante séances réduites et minutes sans bougie — suivi](#variante-séances-réduites-et-minutes-sans-bougie--suivi) · [Audit des interruptions intraminute — ES 2021–2023](#audit-des-interruptions-intraminute--es-20212023) · [Suivi — rejeu diagnostique des interruptions résolues](#suivi--rejeu-diagnostique-des-interruptions-résolues)

## Variante séances réduites et minutes sans bougie — suivi

### Référence et statut

La règle de recherche a été définie avant son essai historique dans [variante-seances-lacunes-ichimoku.md](../protocoles/ichimoku/variante-seances-lacunes-ichimoku.md), version initiale de SHA-256 `09f6187a363c9452d4e7e6924c2e072919aef764d05d08c160120ee61c8568a1`. Elle est distincte du [protocole général](../protocoles/ichimoku/protocole-validation-ichimoku.md). Les années 2021–2023 ont déjà été observées ; 2026 reste préservée.

La variante est implémentée et testée synthétiquement. **Le calendrier complet reste candidat.** Les données OHLCV minute n’établissent pas l’ordre intraminute ni les prix réellement exécutables en MES.

### Comportement implémenté

Pour une séance dont l’horaire est déclaré connu avant l’ouverture, `EsEarlyCloseLiquidation` utilise le plus tôt de 20 h 40 UTC et de la clôture moins 20 minutes. La barre de liquidation est reçue une minute après son début ; son fill à la clôture reste une hypothèse. La sortie de protection garde sa priorité selon les règles existantes. Une liquidation dans une pause, hors séance, ou un calendrier déclaré connu trop tard est refusé. Une séance englobant une autre échéance quotidienne de 20 h 40, par exemple un bloc multi-jours de Thanksgiving, est refusée : une seule liquidation ne suffit pas à en garantir le traitement. Les bougies après liquidation continuent de participer au pivot de la séance suivante.

Une liste `missingBarMinutes` peut être fournie uniquement à la commande diagnostique. Le calendrier exige une déclaration UTC ordonnée et complète, refuse une barre présente à un instant déclaré manquant et refuse les manques à l’ouverture, à la dernière minute, à la liquidation ou dans une pause. Il ne crée ni prix ni bougie. Le moteur refuse une lacune si un ordre ou une position est engagé, si la liste est partielle ou si lacune et pause coïncident ; il réinitialise entièrement les indicateurs avant la reprise. La détection est journalisée à la disponibilité de la première bougie après la lacune, avec chaque minute, contrat et hypothèse. Les signaux restent suspendus pendant le réchauffement des indicateurs.

Le mode Ichimoku `Diagnostic` exige un répertoire de statuts et un manifeste externe avec source, identifiants, bornes et SHA-256, ainsi que le champ `coverageAssumption` fixé à `AssumedCompleteSourceNoTrades`. Il vérifie pour chaque absence un dernier statut `action=7`, `is_trading=Y`, reçu au plus tard au début de la minute, et refuse tout message de statut reçu pendant la minute. Le journal conserve horodatages d’événement et de réception, action, état, identifiant et SHA du statut. La couverture du statut doit être déclarée `AssumedCompleteStatusFeed` : le manifeste et les hashes ne prouvent ni l’authenticité ni la complétude de ce flux. La commande ne relie pas encore automatiquement le CSV OHLCV à son propre manifeste ; son identité et sa provenance demeurent à vérifier séparément. L’API de bas niveau `IchimokuReplay.Run` confie au code appelant la validation des preuves ; les contrôles de statut ci-dessus sont ceux de la console diagnostique.

La référence stricte n’active pas cette variante. Les tests couvrent les bornes, les pauses, les lacunes successives, l’absence de déclaration, les identifiants et hashes, l’état de statut contradictoire, les réservations, le réchauffement, le pivot après liquidation et les frais/glissements. Les tests de courtier couvrent aussi la priorité du stop ou de l’objectif et le refus d’une double touche ambiguë. La revue des changements et des données a été réalisée indépendamment.

### Essai conditionnel Good Friday 2023

L’essai ne porte que sur deux séances ESM3. La source SIFMA a publié le 23 mars l’horaire réduit du 7 avril ; une connaissance publique au 25 mars à 00 h UTC est retenue par prudence, sans preuve de réception effective par QuantForge. L’horaire ordinaire de l’autre séance est également une hypothèse documentée. Le flux de transactions et celui de statuts sont supposés complets ; leur complétude n’est pas démontrée. Le [diagnostic archivé](comparaison-databento-es.md#fichiers-des-diagnostics-ponctuels) regroupe les hypothèses, les séances, les bougies et les raccords sous les noms `data/good-friday-*`. Le manifeste de statuts `data/manifests/databento/GLBX.MDP3/2021-2023/databento-status-evidence-v1.json` reste actif. Avant de rejouer ce diagnostic, contrôler les chemins des protocoles et les empreintes des hypothèses.

La validation des statuts relève 18 minutes déclarées en 17 blocs, donc 17 réinitialisations. Une revue indépendante a vérifié la liste et les heures de détection. Exiger la vérification des statuts lors de tout nouveau contrôle. Sur deux séances, l’initialisation et les réinitialisations dominent.

Les essais de console confirment également le refus d’un fichier de statut absent, d’un SHA ou identifiant contradictoire, d’une hypothèse de couverture inconnue et d’un argument de complétude incorrect.

### Calendrier 2021–2023 et préflight

Les statuts historiques ont permis de construire un **candidat rétrospectif** de 755 séances, avec 185 séances portant une interruption. L’audit conserve 63 interruptions liées à une activité de marché et non assimilables à des pauses planifiées, un statut indéterminé et un snapshot initial non résolu. Le rapprochement indicatif dénombre 61 bougies chevauchant une transition intraminute, une bougie hors intervalle et 392 minutes ouvertes candidates sans bougie. Les horloges diffèrent : les statuts utilisent `ts_event` pour le candidat, tandis que les OHLCV Databento sont agrégées sur `ts_recv` des transactions. Ces chiffres ne certifient pas un calendrier ni une perte de données.

Les sources retrouvées et les recoupements sont dans [calendrier-cme-sources-2022.md](calendrier-cme.md#recoupement-des-exceptions-cme-es--2022) et [calendrier-cme-sources-2021-2023.md](calendrier-cme.md#recoupement-ciblé-des-exceptions-cme-2021-et-2023). Ils distinguent horaires CME, avis de compensation, sources secondaires et statuts ; aucune année n’est déclarée entièrement vérifiée. Le contrôle préalable du calendrier complet échoue encore. Les dates de transaction et la disponibilité du calendrier restent à établir. Le calendrier minute ne suffit pas à représenter les interruptions intraminute. Traiter les absences et les frontières sans modifier silencieusement les données. Le calendrier candidat est local dans `data/tradingCalendars/cme/cme-sessions-status-candidate.json`.

La suite est de compléter les sources CME et les dates de transaction, traiter les interruptions intraminute et les bougies de frontière avec une convention causale séparée, puis contrôler le rattachement effectif des partitions OHLCV à leurs manifestes. Le moteur doit continuer à refuser les cas d’engagement actif pendant une lacune et les blocs multi-jours nécessitant plusieurs liquidations. Ce n’est qu’après ces vérifications qu’un rejeu complet pourra être qualifié selon le protocole.

Un garde conservateur refuse les interruptions imprévues et les états de statut contradictoires, et impose un compte sans engagement aux pauses déclarées. Le rejeu de juin 2022 s'arrête sur l'interruption du 10 juin, tandis que le contrôle Good Friday reste exécutable. Les 13 extraits de statistiques CME apportent des recoupements rétrospectifs mais ne permettent pas de déduire automatiquement les dates de transaction. Vérifier le lien entre le CSV et ses échéances. Consulter [l'audit des interruptions](#audit-des-interruptions-intraminute--es-20212023) et [l'analyse des statistiques](calendrier-cme.md#dates-de-transaction-cme--deux-échantillons-de-statistiques-databento).

## Audit des interruptions intraminute — ES 2021–2023

### Portée et statut

Cet audit complète [le suivi de la variante](#variante-séances-réduites-et-minutes-sans-bougie--suivi). Le calendrier issu des statuts reste rétrospectif et non certifié ; les heures CME `ts_event`, la réception fournisseur `ts_recv` et la réception par la stratégie ne sont pas interchangeables. Les années 2021–2023 sont déjà observées et 2026 reste préservée.

L’audit indicatif croise les bougies OHLCV agrégées sur `ts_recv` avec les interruptions de statut selon `ts_event`. Il identifie 61 bougies chevauchant des interruptions `reason=3` sur 51 dates UTC : 52 contiennent un début et une fin, cinq seulement un début et quatre seulement une fin ; certaines contiennent plusieurs interruptions. La classification change si l’on substitue directement `ts_recv` de statut à `ts_event` : les réceptions en millisecondes après les ouvertures habituelles créent alors de nombreux croisements supplémentaires. Ces comptages ne sont ni un calendrier validé, ni une liste d’erreurs de prix.

Exemple : le 13 juillet 2022 à 12 h 30 UTC, une bougie ESU2 s’étend sur 75,25 points et contient plusieurs transitions. Cette heure coïncide avec l’annonce CPI du [BLS](https://www.bls.gov/schedule/2022/07_sched_list.htm), sans que cela prouve la cause des interruptions. Supprimer systématiquement ces bougies pourrait retirer des mouvements importants.

### Contrôle des engagements

Au début de chaque minute candidate, vérifier séparément positions et ordres en attente. L’échéance de la série locale 2021–2023 reste inconnue. Les événements d’entrée et sortie des rapports sont horodatés à la disponibilité de la bougie. Ces heures ne permettent pas de placer les exécutions exactement par rapport à une interruption. L’absence d’ambiguïté OHLC détectée ne valide donc pas une exécution.

Les fenêtres de juin 2022 sur six et dix séances comportent toutes deux la bougie ESM2 du 10 juin à 12 h 30 UTC. Le périmètre de mars 2021 ne contient aucune des 61 minutes candidates. Cette absence ne valide pas à elle seule son calendrier ni les exécutions simulées.

### Extrait de transactions ESM2 du 10 juin 2022

Pour examiner les deux horloges, prendre comme seuil de contrôle 4 002,75 points. La première transaction **ES** à ce prix ou en dessous dans l’extrait est survenue à 12:30:01.086922705 UTC et a été reçue par le fournisseur à 12:30:01.089508687. L’arrêt de marché a respectivement pour événement 12:30:01.897263831 et réception 12:30:01.905959048 ; la reprise `action=7` a été reçue à 12:30:06.924462882. Le premier franchissement observé précède donc l’arrêt selon les deux horloges.

Les 5 368 transactions reçues dans la minute totalisent 14 017 contrats et correspondent aux valeurs OHLCV de cette minute. Soixante-douze transactions au seuil ou en dessous ont un `ts_event` strictement antérieur à l’événement d’arrêt ; huit autres partagent son `ts_event` exact, sans ordre causal démontré. Le franchissement ES observé avant l’arrêt ne prouve ni le remplissage MES, ni la priorité dans la file, ni la latence réelle. Extrait data/raw/databento/GLBX.MDP3/samples/databento-ESM2-trades-20220610-1220-1240.csv, SHA-256 `62d319cd0ed1fe6f3b93dd4d04542bf7d2752df06d68dcd3ba872d7738d5976c`, devis 0,037913918495 USD ; facturation finale non vérifiée.

### Données complémentaires et traitement prudent

La [variante intraminute](../protocoles/ichimoku/variante-interruptions-intraminute.md) décrit une possibilité limitée et conditionnelle pour une interruption unique entièrement contenue dans une minute et un compte plat. Elle ne permet pas de trancher une suspension avec ordre ou position actif, une interruption qui franchit des minutes, plusieurs suspensions dans une bougie ou une barre hors séance. Aucun tri sur les résultats ne doit être utilisé pour choisir les dates d’une validation.

Pour examiner les 61 minutes, 54 fenêtres élargies et fusionnées ont été devisées gratuitement à 2,563942193984 USD en `trades` ou 3,205019026995 USD en `mbp-1` ; ces fenêtres n’ont pas été téléchargées. `mbp-1` décrit le meilleur carnet, pas le rang d’un ordre dans la file. Les fenêtres élargies ne garantissent pas la présence d’événements ou corrections arbitrairement tardifs. Un éventuel choix de schéma et ses limites doivent être fixés avant acquisition ou analyse supplémentaire.

Deux extraits `statistics` de Thanksgiving 2022 et Noël 2023 corroborent certaines dates de transaction après l’ouverture, sans établir leur connaissance ex ante ; voir [dates de transaction et statistiques](calendrier-cme.md#dates-de-transaction-cme--deux-échantillons-de-statistiques-databento). Le calendrier annuel, les dates de transaction, les frontières et les règles d’exécution restent à vérifier avant un backtest complet.

### Garde conservateur et vérifications

La commande diagnostique refuse désormais les interruptions non programmées, les états inconnus ou contradictoires, et exige les événements de statut attendus aux ouvertures, fermetures et pauses déclarées. Une pause ne peut pas être franchie avec un ordre réservé ou une position ouverte. Les preuves de statut et le calendrier de roulement doivent désigner le même contrat pendant toute la séance. La vérification exploite le flux historique complet pour refuser une expérience avant son exécution : elle ne doit pas servir à sélectionner après coup les séances favorables.

Le contrôle strict de juin 2022 refuse l’événement ESM2 du 10 juin à 12:30:01.897263831 UTC, reçu à 12:30:01.905959048 UTC. Le diagnostic de Good Friday 2023 accepte les 18 minutes manquantes déclarées et entraîne 17 réinitialisations sous l’hypothèse d’horaires connus d’avance. Le traitement spécifique de certaines interruptions à plat est décrit ci-dessous.

Le statut d'ouverture peut être reçu après l'ouverture effective : sa réception avant la fin de la première minute ne prouve pas qu'un ordre aurait pu être exécuté au prix d'ouverture après cette réception. Le CSV de bougies normalisées ne porte pas lui-même l'échéance ; son rattachement exige un contrôle des fichiers et manifestes, ajouté ci-dessous. Les dates de transaction et horaires CME ne sont pas tous établis indépendamment. Il serait donc trompeur de relancer maintenant les trois années comme un historique complet validé.

### Travaux suivants : preuve locale et classificateur

Un lecteur de provenance spécialisé relie désormais les lignes du CSV de rejeu aux partitions brutes et normalisées, au manifeste de chaque échéance et à l'identifiant déclaré par le manifeste de statut. Le chemin de rejeu avec provenance vérifie également le fichier de statut ; voir [format des données](../guides/format-donnees-backtest.md). Ce contrôle ne prouve ni l'authenticité ni l'exhaustivité des flux et ne vérifie pas à lui seul les dates CME.

Le contrôle de provenance porte sur 13 800 bougies de juin 2022 et 2 277 bougies du diagnostic Good Friday. Le diagnostic de juin avec provenance s’arrête sur l’interruption du 10 juin.

Le classificateur strict vérifie une interruption unique et résolue, avec transitions et deux horloges à la nanoseconde. Il refuse les frontières, les retards et les ordres d'événements incertains. L’orchestration doit vérifier les preuves de statut, fournir les transitions complètes et refuser une position ou un ordre avant le traitement de la minute. Par prudence il exige un ordre strict entre événements et réceptions ; ainsi le cas ESM2 du 10 juin 2022 est refusé lorsque les actions 6 et 7 partagent le même `ts_event`, même si leurs réceptions sont ordonnées. Un test synthétique réussi ne prouve aucun remplissage.

L'[inventaire des dates CME](calendrier-cme.md#recherche-ciblée--dates-cme-et-changement-de-séance-es) complète notamment Good Friday 2021 et documente la suppression, à partir de la séance du 28 juin 2021, de la pause quotidienne de 15:15 à 15:30 heure de Chicago pour ES et MES. Il ne couvre pas toutes les exceptions et dates de transaction.

Le mode diagnostique dédié utilise ce classificateur, avec vérification des preuves, de la présence des bougies et de l'absence d'engagement. Les essais, refus et limites actuels sont décrits dans [le suivi du raccordement](#suivi--rejeu-diagnostique-des-interruptions-résolues). Les commandes antérieures et les témoins restent distincts.

## Suivi — rejeu diagnostique des interruptions résolues

### Portée

Ce travail met en œuvre une partie de la [variante figée](../protocoles/ichimoku/variante-interruptions-intraminute.md), sans modifier le témoin ni les règles de signal. Il ne valide ni la rentabilité, ni les remplissages, ni le calendrier CME. Les années 2021–2023 ont déjà été étudiées ; 2026 reste préservée.

Le mode Ichimoku `Resolved` demande les mêmes entrées que `Provenance`. Il vérifie les partitions OHLCV, le roulement et les identifiants de statut, puis classe toutes les interruptions rencontrées. Une preuve doit correspondre à une bougie présente et à une échéance unique. Une anomalie non résolue bloque tout le rejeu, sans filtrer les jours ou remplacer les barres. Les preuves conservent les horloges d'événement et de réception fournisseur à la nanoseconde.

Le moteur reçoit ensuite les minutes vérifiées ; une interruption n'est admise qu'à plat, sans ordre réservé, avant observation de la bougie. Il refuse aussi les frontières de séance et de pause, la liquidation, une lacune adjacente ou un changement d'échéance non pris en charge. La bougie originale alimente les indicateurs à sa disponibilité. Un résultat n'est émis que si tout le rejeu réussit. La vérification rétrospective des statuts tardifs peut bloquer l'expérience entière, mais ne sert pas à attribuer rétroactivement des exécutions ou sélectionner des séances.

L'acceptation suppose explicitement des flux de statut et de transactions complets et authentiques, ainsi qu'une disponibilité de la bougie à sa clôture ; ces hypothèses ne sont pas prouvées. Le moteur ne connaît ni le carnet ni la priorité de l'ordre. Le classificateur exige un ordre conservateur des transitions : des actions 6 et 7 avec même heure d'événement peuvent être refusées même si leurs réceptions sont ordonnées. Les données de 2026 ne sont pas nécessaires à cet essai.

### Vérification synthétique

Un scénario entièrement fictif dans data/resolved-cli-synthetic-v1/ contient deux séances, 122 bougies et une interruption suivie d'une reprise. Le test de console vérifie le rattachement aux sources fictives et affiche une preuve et une minute traitée ; aucune transaction n'est déduite. Une variante avec indication de prix intermédiaire affiche une preuve contenant les trois transitions. Une autre variante, dont la reprise est reçue après la fin de la minute, est refusée sans rapport de performance. Les tests xUnit vérifient également le refus avec un ordre en attente ou une position ouverte et les frontières.

Sur les deux séances Good Friday 2023, le chemin complet conserve 18 minutes manquantes déclarées et 17 réinitialisations. Aucun événement d'interruption résolue n'y est admis. Le rejeu de dix séances de juin 2022 est refusé pour ESM2 le 10 juin à 12:30 UTC, le statut Trading préalable n'étant pas établi par le contrôle conservateur. Ces essais ne démontrent ni la validité économique ni la connaissance effective des horaires.

Les indications 6 isolées et les reprises 7 non planifiées doivent être refusées si elles ne sont pas incluses dans une preuve complète.

### Ce qui reste ouvert

Les horaires et dates de transaction ne sont pas établis pour toutes les séances CME, ni leur disponibilité ex ante ; voir [les sources complémentaires](calendrier-cme.md#dates-cme--recoupements-réglementaires-complémentaires). La règle conservatrice ne tranche pas les interruptions multiples, tardives ou avec engagement. Le rapprochement ES/MES et les hypothèses de coûts et d'exécution restent limités. Aucun résultat économique complet ne doit être qualifié d'historique vérifié tant que ces points ne sont pas résolus.

### Contournements étudiés après observation

Un préflight indépendant a contrôlé les octets et les lignes des 13 partitions contre les sources et manifestes, sans erreur relevée. Parmi les 63 interruptions recensées, 60 ont plusieurs statuts préalables au même `ts_event` : 53 groupes à l'ouverture programmée et 7 à une reprise après interruption ; les trois autres ont pour dernier statut reçu un état différent de Trading. Ce comptage ne prouve ni l'exhaustivité du flux ni le calendrier : les 755 séances candidates sont rétrospectives. Le rapprochement indépendant PowerShell a confirmé ces décomptes.

La [variante distincte des heures d'événement égales](../protocoles/ichimoku/variante-statuts-horloge-egale.md), définie après observation, autorise sous conditions certaines répétitions et certains statuts de reprise reçus dans la minute ; elle ne permet aucune exécution intraminute ni aucun engagement actif. Sur les dix séances de juin 2022, le contrôle du statut préalable peut alors être franchi. Tout ordre ou toute position en cours lors de l’interruption du 10 juin à 12 h 30 UTC impose toujours un arrêt.

Les 20 blocs fériés candidats de plus de 24 heures et une proposition de liquidations avant pauses, conservant un seul pivot, sont décrits dans [le contrat diagnostique](contrat-calendrier-blocs-feries-diagnostic.md). La disponibilité du calendrier et les dates de transaction restent non établies ; la proposition n'est pas implémentée et modifierait les horaires de sortie de la stratégie.
