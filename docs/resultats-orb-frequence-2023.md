# Comparaison exploratoire ORB de fréquence en 2023

## Portée et résultat

Rejeu du [protocole figé](proposition-recherche-orb-hebdomadaire.md), sur dix actions américaines du cache SIP 2023, déjà exposées à la recherche. Après 14 séances d'initialisation, les rapports couvrent les mêmes 236 séances du 24 janvier au 29 décembre. La variante n'autorise les entrées que lors de la première séance de la semaine, avec trois candidats au maximum ; les autres jours alimentent l'historique. Aucun résultat n'établit la rentabilité future. La comparaison cash est calculée séparément : 2 200 USD constants, sans intérêts ni frais.

| Mesure (USD sauf indication) | ORB quotidien | ORB hebdomadaire | Cash |
| --- | ---: | ---: | ---: |
| Capital initial | 2 200 | 2 200 | 2 200 |
| Résultat brut | 79,130000 | 11,580000 | 0 |
| Frais | 154,470016 | 49,415128 | 0 |
| Résultat net | -75,340016 | -37,835128 | 0 |
| Capital final | 2 124,659984 | 2 162,164872 | 2 200 |
| Transactions closes | 178 | 57 | 0 |
| Séances avec transaction | 110 | 35 | 0 |
| Drawdown maximal aux clôtures | 100,088344 | 54,232404 | 0 |

Le modèle de frais est de 0,70 USD par aller-retour et 4 points de base du nominal d'entrée, sans glissement supplémentaire ; il ne constitue pas un devis réel. La variante perd 37,504888 USD de moins que le quotidien mais reste sous cash ; les deux résultats bruts sont absorbés par les frais simulés. Le drawdown indiqué est calculé aux clôtures et ne borne pas la baisse intrajournalière. Les arrêts ne garantissent pas la perte maximale.

## Résultat net par période

Sommes des résultats nets journaliers, en USD, incluant toutes les séances sans transaction ; les mois d'initialisation ne représentent pas un mois complet négociable. Le cash vaut zéro à chaque période.

| Mois 2023 | Quotidien | Hebdomadaire | Cash |
| --- | ---: | ---: | ---: |
| Janvier | -16,973248 | 0,000000 | 0 |
| Février | -9,395420 | -12,144060 | 0 |
| Mars | -1,653476 | -11,055564 | 0 |
| Avril | -7,970040 | -15,014260 | 0 |
| Mai | 16,675200 | -9,845672 | 0 |
| Juin | -11,627444 | -2,338160 | 0 |
| Juillet | -8,246980 | 1,808920 | 0 |
| Août | 4,759356 | 47,276960 | 0 |
| Septembre | -34,120832 | -20,015224 | 0 |
| Octobre | -6,787132 | -15,477228 | 0 |
| Novembre | 0,000000 | -12,500624 | 0 |
| Décembre | 0,000000 | 11,469784 | 0 |

| Trimestre 2023 | Quotidien | Hebdomadaire | Cash |
| --- | ---: | ---: | ---: |
| T1, partiel | -28,022144 | -23,199624 | 0 |
| T2 | -2,922284 | -27,198092 | 0 |
| T3 | -37,608456 | 29,070656 | 0 |
| T4 | -6,787132 | -16,508068 | 0 |

La variante présente trois mois positifs, huit négatifs et un nul ; son seul trimestre positif est le troisième. Le quotidien a deux mois positifs, huit négatifs et deux nuls ; aucun trimestre positif. Ces périodes ne constituent pas des observations indépendantes ni une preuve de revenu régulier.

## Activité et suspension

Sur les 49 semaines civiles représentées dans les 236 séances, y compris la première semaine partielle, 12 ne comportent aucune transaction quotidienne et 14 aucune transaction hebdomadaire. Les 35 jours actifs hebdomadaires correspondent à 35 semaines ; la première semaine, commencée avant la fin de l'initialisation, n'est pas reportée. Une semaine sans transaction ne signifie pas nécessairement absence de signal.

Le rapport quotidien comporte 344 événements `Armed`, 251 `Breakout`, 73 `Rejected`, 178 `Filled` et 62 événements `Suspended` ; le premier `Suspended` est le 3 octobre, motif `DrawdownLimit`, et le dernier le 29 décembre. Le verrou de drawdown persiste ensuite : les mois de novembre et décembre nuls ne sont donc pas des résultats de stratégie librement active. Le rapport hebdomadaire comporte 74 `Armed`, 57 `Breakout`, 57 `Filled`, aucun `Rejected` ni `Suspended`. Ces compteurs décrivent des événements du journal, pas nécessairement des ordres distincts au sens d'un courtier. Les sorties enregistrées sont 144 stops et 34 liquidations pour le quotidien, 47 stops et 10 liquidations pour l'hebdomadaire.

## Limites d'interprétation

L'univers fixe a été sélectionné rétrospectivement, comporte un biais de sélection et ne couvre pas les ETF. Les données brutes, les opérations sur titres, leur disponibilité effective, les droits et le calendrier doivent être appréciés selon le protocole ; les empreintes n'établissent ni l'exhaustivité ni les droits d'utilisation. Les exécutions minute sont simulées, sans carnet, latence réelle ni preuve de remplissage ; spread et impacts réels peuvent différer. Les frais fixes de compte et de données, le change et les impôts sont exclus. Le cash constant n'est pas un placement rémunéré. Les portefeuilles divergent au fil des transactions et des suspensions : l'écart de performance ne démontre aucun effet prédictif du jour choisi. Le taux de change fixe est une hypothèse, non une conversion de performance réalisée. 2026 demeure réservée ; aucun résultat prospectif n'est revendiqué.

## Traçabilité locale

SHA-256 des fichiers complets, calculés après les rejeux ; les rapports et manifestes restent dans `results/`, hors Git. Les manifestes documentent les entrées et les assemblages utilisés ; leur empreinte ne remplace pas l'audit des sources.

| Fichier | SHA-256 |
| --- | --- |
| `results/orb-frequence-temoin-v1.json` | `B33C8D72932B9DA58D866A12DCDF90C005AB206F08449E71E86AC05E1FCB4878` |
| `results/orb-frequence-temoin-v1.manifest.json` | `BFBA7E4F0899F2FD795E02C2B313EC50C65D796D08BCE12508FEDD36259F4167` |
| `results/orb-frequence-hebdomadaire-v1.json` | `0546F299D6E55F9FE44BFB74D122EDFD3950F6E1B4301EC8BFDB6CE902D963D6` |
| `results/orb-frequence-hebdomadaire-v1.manifest.json` | `71BE8D2E10229787DB3B6B4A52EC5A3C5A38A52E9B0FDE0B57789849DC124EB4` |
| `docs/proposition-recherche-orb-hebdomadaire.md` | `F95A15BDE202DE2A13DCB125B7600DA49C208D1CB4023581968B1D29C9EE963F` |
