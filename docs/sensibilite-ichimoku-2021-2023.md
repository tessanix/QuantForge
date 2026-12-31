# Sensibilité exploratoire d’Ichimoku ES 53, 2021–2023

**Réserve ajoutée après cet essai :** le rapprochement des statuts a identifié des interruptions intraminute pendant lesquelles le témoin avait des engagements simulés. Le mode OHLC n’en tenait pas compte ; les résultats et le stress ci-dessous ne valident donc pas ces exécutions. Voir [audit des interruptions](audit-interruptions-intraminute.md). Le témoin et ses rapports sont conservés sans modification.

## Protocole

Le témoin est le rejeu local déjà documenté dans sprint-01.md. Il a été reproduit à l’identique, avec la même empreinte du rapport. Les sept scénarios de coûts ont été définis avant leur exécution. Chacun rejoue intégralement le même flux, avec un capital de 50 000 USD, un risque maximal théorique de 100 USD par opération, une marge MES hypothétique de 1 000 USD et des frais ES fixés à 4 USD par contrat. Les frais MES sont exprimés en USD par contrat aller-retour et le glissement en ticks de 1,25 USD appliqués à la sortie. Les coûts contribuent au dimensionnement. Aucun barème réel n’est supposé.

Les prix ES représentent des exécutions MES hypothétiques. L’échéance, l’ajustement, le spread et la liquidité MES ne sont pas connus. Le regroupement à 22 h UTC, les lacunes et le mode intraminute correspondent au témoin. Aucune suspension automatique des pertes ou du drawdown, aucun appel de marge, aucun roulement ni coût de roulement. Les résultats restent exploratoires et 2026 n’a pas été utilisée.

## Frais et glissement

| Scénario | Frais MES USD | Glissement ticks | Transactions | Contrats cumulés | Net USD | Profit factor net | Drawdown réalisé % |
|---|---:|---:|---:|---:|---:|---:|---:|
| Témoin | 1 | 1 | 1 058 | 1 058 | 5 223,25 | 1,183 | 2,577 |
| Frais nuls | 0 | 1 | 1 058 | 1 227 | 6 770,00 | 1,216 | 2,86 |
| Frais doublés | 2 | 1 | 1 058 | 1 058 | 4 165,25 | 1,143 | 2,78 |
| Frais quadruplés | 4 | 1 | 1 058 | 1 058 | 2 049,25 | 1,068 | 3,39 |
| Glissement nul | 1 | 0 | 1 058 | 1 227 | 7 076,75 | 1,227 | 2,80 |
| Glissement doublé | 1 | 2 | 1 058 | 1 058 | 3 900,75 | 1,134 | 2,83 |
| Glissement quadruplé | 1 | 4 | 1 058 | 1 058 | 1 255,75 | 1,041 | 3,66 |

Le drawdown est calculé après chaque transaction close, sans valorisation latente. Les sept rejeux ont les mêmes dates d’entrée et sortie et les mêmes contrats MES. Avec frais ou glissement nuls, 169 transactions utilisent un contrat supplémentaire. Les différences de résultat incluent donc un changement d’exposition. Les quatre variantes plus coûteuses gardent les mêmes quantités que le témoin. Chaque scénario compte 63 minutes ambiguës et 14 liquidations tardives.

| Résultat net USD par année de sortie | 2021 | 2022 | 2023 |
|---|---:|---:|---:|
| Témoin | 1 255,75 | 2 184,25 | 1 783,25 |
| Frais de 4 USD | 301,75 | 1 113,25 | 634,25 |
| Glissement de 4 ticks | 63,25 | 845,50 | 347,00 |
| Stress intraminute | 1 112,00 | 1 177,25 | 1 616,00 |

À transactions et quantités constantes, le résultat avant les 1 058 USD de frais et les 1 322,50 USD de glissement du témoin vaut 7 603,75 USD, soit environ 7,19 USD par contrat. Au glissement fixe de 1,25 USD, le seuil arithmétique est environ 5,94 USD de frais par aller-retour. Ce seuil est une analyse statique et ne prédit pas le résultat d’un rejeu avec dimensionnement, refus ou exécutions différents.

## Stress des ambiguïtés

Le moteur enregistre désormais les heures de début et de réception et le motif des minutes ambiguës. Le rejeu témoin instrumenté retrouve exactement les 1 058 transactions et les montants du rapport initial. Il indique 5 minutes d’entrée et protection et 58 minutes avec position ouverte et ordre intraminute incertain. Ces nombres désignent des minutes, pas des opérations distinctes.

La variante stress ferme à l’extrême adverse de toute minute ambiguë, avec frais et glissement du témoin. Pour une entrée limite, cet extrême peut précéder le remplissage réel. C’est une hypothèse contrefactuelle sévère, pas un prix nécessairement exécutable ni une borne garantie du résultat portefeuille. La suite est rejouée intégralement.

| Mesure | Témoin instrumenté | Stress intraminute |
|---|---:|---:|
| Net USD | 5 223,25 | 3 905,25 |
| Transactions | 1 058 | 1 061 |
| Profit factor net | 1,183 | 1,132 |
| Drawdown réalisé % | 2,577 | 2,489 |
| Minutes ambiguës rencontrées | 63 | 28 |

Les 1 058 entrées du témoin se retrouvent dans le stress. Parmi elles, 28 transactions changent de sortie ou de résultat et trois entrées supplémentaires apparaissent après libération anticipée du portefeuille. La différence de 1 318 USD combine les sorties stressées et ces nouvelles possibilités d’entrée. Le drawdown réalisé inférieur du stress ne démontre pas un risque inférieur. Les 14 liquidations tardives et les lacunes restent communes aux deux parcours.

## Traçabilité et validation

Les configurations et rapports détaillés sont locaux sous results/sensitivity-2021-2023, exclus de Git. Le manifeste results/sensitivity-2021-2023.manifest.json conserve les empreintes des données, configurations, résultats et binaires. Les sept scénarios de coûts utilisent les binaires du témoin historique. Les deux rejeux de traçage et stress utilisent les binaires instrumentés et ont été comparés sur les transactions. Le code est local et non commité.

La commande de base est dotnet run --no-build --project src/QuantForge.Console -- ichimoku-csv-observed <configuration.json> data/ES-2021-2023.csv. Modifier mesRoundTripFeeUsd et exitSlippageTicks dans une copie de la configuration pour chaque scénario. Le booléen stressAmbiguity active le stress uniquement en mode exploratoire. Les fichiers sources et résultats ne sont pas écrasés par la commande elle-même.

Compilation sans avertissement, 183 tests réussis, deux exemples console du README exécutés. Revue indépendante des résultats et du traitement intraminute. Ces résultats ne valident ni la rentabilité prospective ni le coût réel de négociation.
