# Comparaison exploratoire ORB avec protection en 2023

## Périmètre et résultat

Rejeu du [protocole figé](protocole-orb-protection-v1.md) et de ses [précisions d’exécution](precision-orb-protection-v1.md), sur dix actions américaines du cache SIP 2023 déjà utilisées en recherche. Après 14 séances d’initialisation, les rapports couvrent les mêmes 236 séances du 24 janvier au 29 décembre. La variante ajoute une cible à 1 R et une protection après quasi-contact du stop ; elle ne reproduit pas toute la stratégie Ichimoku. Le témoin liquide est calculé séparément : 2 200 USD constants, sans intérêts ni frais.

| Mesure (USD sauf indication) | ORB quotidien | ORB protection | Liquidités |
| --- | ---: | ---: | ---: |
| Capital initial | 2 200 | 2 200 | 2 200 |
| Résultat brut | 79,130000 | −32,170000 | 0 |
| Frais | 154,470016 | 73,835616 | 0 |
| Résultat net | −75,340016 | −106,005616 | 0 |
| Capital final | 2 124,659984 | 2 093,994384 | 2 200 |
| Transactions closes | 178 | 85 | 0 |
| Séances avec transaction | 110 | 52 | 0 |
| Drawdown maximal aux clôtures | 100,088344 | 107,757036 | 0 |

Le modèle de frais suppose 0,70 USD par aller-retour et 4 points de base du nominal d’entrée, sans glissement supplémentaire ; ce n’est pas un devis de courtier. La variante perd 30,665600 USD de plus que le témoin et 106,005616 USD de plus que les liquidités. Son drawdown aux clôtures vaut 4,898 % du sommet ; il ne mesure pas toute baisse intrajournalière. Les stops ne garantissent pas la perte maximale.

## Résultat net par période

Sommes des résultats nets journaliers, en USD, incluant les séances sans transaction. Janvier et le premier trimestre sont partiels après l’initialisation. Le témoin liquide vaut zéro pour chaque période.

| Mois 2023 | Quotidien | Protection | Liquidités |
| --- | ---: | ---: | ---: |
| Janvier | −16,973248 | −9,173248 | 0 |
| Février | −9,395420 | −34,085420 | 0 |
| Mars | −1,653476 | −30,303476 | 0 |
| Avril | −7,970040 | −21,871112 | 0 |
| Mai | 16,675200 | −10,572360 | 0 |
| Juin | −11,627444 | 0 | 0 |
| Juillet | −8,246980 | 0 | 0 |
| Août | 4,759356 | 0 | 0 |
| Septembre | −34,120832 | 0 | 0 |
| Octobre | −6,787132 | 0 | 0 |
| Novembre | 0 | 0 | 0 |
| Décembre | 0 | 0 | 0 |

| Trimestre 2023 | Quotidien | Protection | Liquidités |
| --- | ---: | ---: | ---: |
| T1, partiel | −28,022144 | −73,562144 | 0 |
| T2 | −2,922284 | −32,443472 | 0 |
| T3 | −37,608456 | 0 | 0 |
| T4 | −6,787132 | 0 | 0 |

La variante est négative sur chacun de ses cinq mois actifs. Les sept mois suivants sont nuls sous suspension, et ne montrent pas que la stratégie active serait restée à l’équilibre. Ces périodes ne sont pas indépendantes et ne constituent pas une estimation du revenu futur.

## Activité, sorties et suspension

Le témoin compte 144 sorties sur stop et 34 liquidations programmées. La variante compte 50 stops, 35 cibles et aucune liquidation ; six événements `StopRaised` attestent un relèvement du stop. Ces événements sont des enregistrements simulés. Le taux de transactions gagnantes atteint 41,18 % contre 18,54 % pour le témoin, mais la variante demeure déficitaire : une fréquence de gains plus élevée ne suffit pas à couvrir les pertes et frais.

Le premier événement `Suspended` apparaît le 16 mai pour la variante, motif `DrawdownLimit` ; le journal en compte 158 jusqu’au 29 décembre. Pour le témoin, la première suspension apparaît le 3 octobre et le journal en compte 62 jusqu’au 29 décembre. Le verrou persistant explique l’arrêt des transactions, et les comptes de suspension sont des événements, pas des suspensions indépendantes. Les deux parcours ont chacun leur trésorerie et leurs limites : leurs transactions et leur exposition divergent au fil du temps. L’écart final ne mesure donc pas l’effet isolé des seules sorties sur des entrées figées.

## Limites et traçabilité

L’univers de dix titres est fixé rétrospectivement et ne couvre pas les ETF ; 2023 a déjà été observée et ne constitue pas un hors-échantillon indépendant. Les données sont brutes ; opérations sur titres, disponibilité effective, droits, spread, liquidité et remplissage réel restent à vérifier. Les observations ponctuelles utilisées pour la cible peuvent manquer un franchissement intraminute ; le plus bas de la minute sert à simuler les stops. L’ordre de réception à une frontière minute est une hypothèse explicite, non une propriété démontrée du fournisseur. Le change fixe, l’absence d’intérêts, les coûts de compte et de données et la fiscalité limitent aussi la comparaison. Aucune conclusion prospective ni passage au réel n’est revendiqué ; 2026 demeure réservée.

Le protocole initial et ses précisions ont été figés en LF avant le premier rejeu V1 ; les copies originales sont conservées sous `results/protocole-orb-protection-v1.md.original` et `results/precision-orb-protection-v1.md.original`. Après ce premier résultat, les documents de référence ont été convertis en CRLF et la référence d'empreinte dans les précisions a été mise à jour, sans changer les règles. Les mêmes rejeux ont été répétés en V2 pour la conformité CRLF : les rapports V1 et V2 sont identiques octet pour octet ; les manifestes V1 et les fichiers originaux sont conservés.

La comparaison indépendante confirme que les métriques et les 236 séances du témoin sont identiques à celles du rapport local `results/orb-2023.json`. Les fichiers restent dans `results/`, hors Git. Les manifestes identifient les entrées, assemblages et rapports, sans prouver que les binaires ont été compilés depuis les sources inventoriées.

| Fichier | SHA-256 |
| --- | --- |
| `results/orb-protection-temoin-v2.json` | `B33C8D72932B9DA58D866A12DCDF90C005AB206F08449E71E86AC05E1FCB4878` |
| `results/orb-protection-temoin-v2.manifest.json` | `6BBE10E879B7A12BF20A1C0E24642BE1522665E9DB08587E392C5CEFB6EC9457` |
| `results/orb-protection-v2.json` | `402D0BC4C8300BED320DF3E2AEDB343552AA3318EDAFD3FA23BB5047E05EDD10` |
| `results/orb-protection-v2.manifest.json` | `97DB4675F4154E0E01C5441AB3C40814D865A6BD1BBAE0737E42802689541037` |
| `docs/protocole-orb-protection-v1.md` | `81BB36FB3561793862A701DCCFF84DAA9B7B9A736B3AEBB3B23C0E6580706ABC` |
| `docs/precision-orb-protection-v1.md` | `97E58F086AF2FE37404F5B0B6F096648BD4AEBA7B45D9D54D91B7CD9D1F5F85A` |