# Suivi — rejeu diagnostique des interruptions résolues

## Portée

Ce travail met en œuvre une partie de la [variante figée](variante-interruptions-intraminute.md), sans modifier le témoin ni les règles de signal. Il ne valide ni la rentabilité, ni les remplissages, ni le calendrier CME. Les années 2021–2023 ont déjà été étudiées ; 2026 reste préservée.

La commande `ichimoku-csv-v1-resolved` prend les mêmes arguments que `ichimoku-csv-v1-provenance`. Elle vérifie les partitions OHLCV, le roulement et les identifiants de statut, puis classe toutes les interruptions rencontrées. Une preuve doit correspondre à une bougie présente et à une échéance unique. Une anomalie non résolue bloque tout le rejeu, sans filtrer les jours ou remplacer les barres. Les preuves conservent les horloges d'événement et de réception fournisseur à la nanoseconde.

Le moteur reçoit ensuite les minutes vérifiées ; une interruption n'est admise qu'à plat, sans ordre réservé, avant observation de la bougie. Il refuse aussi les frontières de séance et de pause, la liquidation, une lacune adjacente ou un changement d'échéance non pris en charge. La bougie originale alimente les indicateurs à sa disponibilité. Un résultat n'est émis que si tout le rejeu réussit. La vérification rétrospective des statuts tardifs peut bloquer l'expérience entière, mais ne sert pas à attribuer rétroactivement des exécutions ou sélectionner des séances.

L'acceptation suppose explicitement des flux de statut et de transactions complets et authentiques, ainsi qu'une disponibilité de la bougie à sa clôture ; ces hypothèses ne sont pas prouvées. Le moteur ne connaît ni le carnet ni la priorité de l'ordre. Le classificateur exige un ordre conservateur des transitions : des actions 6 et 7 avec même heure d'événement peuvent être refusées même si leurs réceptions sont ordonnées. Les données de 2026 ne sont pas nécessaires à cet essai.

## Vérification synthétique

Un scénario entièrement fictif dans data/resolved-cli-synthetic-v1/ contient deux séances, 122 bougies et une interruption suivie d'une reprise. Le test de console vérifie le rattachement aux sources fictives et affiche une preuve et une minute traitée ; aucune transaction n'est déduite. Une variante avec indication de prix intermédiaire affiche une preuve contenant les trois transitions. Une autre variante, dont la reprise est reçue après la fin de la minute, est refusée sans rapport de performance. Les tests xUnit vérifient également le refus avec un ordre en attente ou une position ouverte et les frontières.

Sur les deux séances Good Friday 2023, le chemin complet conserve 18 minutes manquantes déclarées, 17 réinitialisations et aucune transaction ; aucun événement d'interruption résolue n'y est admis. Le rejeu de dix séances de juin 2022 est refusé pour ESM2 le 10 juin à 12:30 UTC, le statut Trading préalable n'étant pas établi par le contrôle conservateur. Ces essais ne démontrent ni la validité économique ni la connaissance effective des horaires.

Le rapport synthétique est results/resolved-cli-synthetic-v1.json, SHA-256 `ad2d038351b8d673e39c55f53329c973a377bb5cd813f35b2eb2bbe551cc200c`. Le rapport Good Friday est results/resolved-good-friday-2023-v1.json, SHA-256 `5bec043a2acc64b32ec263425b6106d3bf0c8069fca6828bede641467386b0a3`. Les données et rapports sont locaux et ignorés par Git ; aucun témoin n'est remplacé. Le rapport strict de mars 2021 reste identique octet pour octet. La compilation et 332 tests ont réussi ; les deux exemples de la console ont été rejoués. La revue indépendante couvre notamment les indications 6 isolées et les reprises 7 non planifiées, refusées si elles ne sont pas incluses dans une preuve complète.

## Ce qui reste ouvert

Les horaires et dates de transaction ne sont pas établis pour toutes les séances CME, ni leur disponibilité ex ante ; voir [les sources complémentaires](dates-cme-recherche-complement.md). La règle conservatrice ne tranche pas les interruptions multiples, tardives ou avec engagement. Le rapprochement ES/MES et les hypothèses de coûts et d'exécution restent limités. Aucun résultat économique complet ne doit être qualifié d'historique vérifié tant que ces points ne sont pas résolus.

## Contournements étudiés après observation

Un préflight indépendant a contrôlé les octets et les lignes des 13 partitions contre les sources et manifestes, sans erreur relevée. Parmi les 63 interruptions recensées par l'audit existant, 60 ont plusieurs statuts préalables au même `ts_event` : 53 groupes à l'ouverture programmée et 7 à une reprise après interruption ; les trois autres ont pour dernier statut reçu un état différent de Trading. Ce comptage ne prouve ni l'exhaustivité du flux ni le calendrier : les 755 séances candidates sont rétrospectives. Rapport local results/preflight-coverage-independent-2021-2023.json, SHA-256 `0e9a57efeb3ac9048c831220f6965c54740da75af412e82f23de5e1143445e1f` ; rapprochement indépendant PowerShell sans divergence.

La [variante distincte des heures d'événement égales](variante-statuts-horloge-egale.md), définie après observation, autorise sous conditions certaines répétitions et certains statuts de reprise reçus dans la minute ; elle ne permet aucune exécution intraminute ni aucun engagement actif. Sur les dix séances déjà vues de juin 2022, elle dépasse le refus du préstatut mais s'arrête sur la position active du 10 juin à 12:30. Aucun rapport de performance complet n'est produit. Le stop théorique et les incertitudes sur la cible sont examinés séparément dans [le diagnostic de position](diagnostic-position-esm2-20220610.md).

Les 20 blocs fériés candidats de plus de 24 heures et une proposition de liquidations avant pauses, conservant un seul pivot, sont décrits dans [le contrat diagnostique](contrat-calendrier-blocs-feries-diagnostic.md). La disponibilité du calendrier et les dates de transaction restent non établies ; la proposition n'est pas implémentée et modifierait les horaires de sortie de la stratégie.
