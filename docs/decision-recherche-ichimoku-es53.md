# Ichimoku ES 53 — analyse de décision sur le témoin disponible

## Décision proposée

Conserver la stratégie comme piste de recherche, mais **suspendre la reconstruction exhaustive** tant qu'un contrôle court des coûts et du capital n'a pas montré qu'elle reste plausible. Les résultats existants sont encourageants mais fragiles et ne constituent pas une validation prospective. Les paramètres ont été choisis après examen de nombreux essais, et les années 2021–2023 ont déjà participé à la recherche.

La prochaine étape utile est de chiffrer, pour un contrat MES et le courtier réellement envisagé, commissions aller-retour, spread, glissement d'entrée et de sortie, frais de roulement et coûts fixes, puis de vérifier la marge et le risque sur le capital envisagé. Figer les hypothèses avant de refaire des calculs. Si ces coûts dépassent la marge observée ou si le risque n'est pas compatible avec le compte, archiver ou déprioriser le candidat ; si le test est favorable, poursuivre par une validation limitée des exécutions et du calendrier. Les années 2021–2023 restent des données de recherche déjà vues ; aucun résultat de ce document n'est hors échantillon.

## Ce qui a été réellement testé

Le témoin [documenté](protocole-validation-ichimoku.md) utilise les prix ES locaux comme proxy d'un contrat MES, un capital fictif de 50 000 USD, un risque théorique de 100 USD par opération, une marge MES hypothétique de 1 000 USD, 1 USD de frais aller-retour et un tick de 1,25 USD de glissement à la sortie. Les coûts sont hypothétiques et ne comprennent pas entièrement le spread, le glissement d'entrée, la liquidité MES, les frais de roulement ni les coûts fixes. Le contrat local et son ajustement ne sont pas établis. Les seuils de risque ne garantissent pas la perte maximale en cas de gap.

Les empreintes du fichier de données, de la configuration et du rapport témoin concordent avec leur manifeste. Les DLL présentes actuellement diffèrent des DLL historiques et le code comportait alors des modifications non commitées : HEAD seul ne suffit pas à garantir la reproduction exacte de ce calcul.

## Résultats du témoin

| Mesure | Valeur |
| --- | ---: |
| Transactions closes | 1 058 |
| Gagnantes | 605 (57,18 %) |
| Gain moyen par gagnante | 55,88 USD |
| Perte moyenne par perdante | −63,10 USD |
| Résultat net total simulé | +5 223,25 USD |
| Gain net moyen | +4,94 USD par transaction |
| Profit factor net | 1,183 |
| Drawdown maximal après clôtures | 1 333,25 USD, soit 2,577 % du sommet |
| Mois positifs / négatifs | 24 / 12 |
| Plus longue période sous un sommet réalisé | environ 275 jours calendaires |
| Plus longue série de pertes | 11 transactions, −841 USD cumulés |

Le net est +1 255,75 USD en 2021, +2 184,25 USD en 2022 et +1 783,25 USD en 2023 ; cela ne constitue pas trois validations indépendantes. La moyenne de 5 223,25 / 36, soit environ 145 USD par mois, masque 12 mois négatifs et ne prédit pas un revenu mensuel. Le drawdown ne contient pas les pertes latentes ou intraminute, ni la marge et les appels de marge. Le résultat avec 50 000 USD ne peut être extrapolé à un compte envisagé de 2 000 EUR ; à titre d'échelle seulement, 100 USD de risque théorique par opération représentent environ 4,55 % de 2 200 USD, au taux illustratif de 1,10 USD/EUR.

La période sous un sommet va du 8 novembre 2021 au retour au sommet le 10 août 2022, selon les clôtures disponibles. La série de 11 pertes de mars 2023 représente −841 USD ; à titre de comparaison seulement, cela représente environ 38 % d'un capital hypothétique de 2 200 USD, sans prétendre que le même parcours ou les mêmes positions seraient possibles avec ce capital.

Les 10 meilleurs gains totalisent 1 351,25 USD ; retirer ces gains du total donne +3 872 USD. Les 20 meilleurs totalisent 2 640 USD ; leur retrait donne +2 583,25 USD. Ces suppressions sont des comparaisons descriptives, pas des rejeux de portefeuille : des sorties différentes peuvent modifier les opérations suivantes.

La répartition descriptive donne 610 opérations à l'achat (+3 478,75 USD) et 448 à la vente (+1 744,50 USD), sens rapproché des signaux du rapport et PnL contrôlés. Cette différence est observée après sélection ; elle ne justifie pas de supprimer les ventes a posteriori. Calculs détaillés dans results/witness-distribution-analysis-v2.json, SHA-256 `232b4e25581864cc0d456f85e44ac60065d0a8799c85d19817f5b211b95a60ee`, produit par data/analysis-witness-distribution-v2.cjs ; ces fichiers sont locaux et ignorés par Git.

## Sensibilité et risque

Les scénarios de [sensibilité déjà rejoués](sensibilite-ichimoku-2021-2023.md) gardent séparément le résultat positif, mais l'avantage diminue fortement :

| Hypothèse MES, par contrat | Net USD | Profit factor |
| --- | ---: | ---: |
| Témoin : 1 USD aller-retour, 1 tick de sortie | +5 223,25 | 1,183 |
| 4 USD aller-retour, 1 tick de sortie | +2 049,25 | 1,068 |
| 1 USD aller-retour, 4 ticks de sortie | +1 255,75 | 1,041 |

À trajectoire et quantité inchangées, un tick de sortie supplémentaire coûte 1,25 × 1 058 = 1 322,50 USD ; un dollar de frais supplémentaires coûte 1 058 USD. Le résultat brut reconstitué avant frais et glissement de sortie du témoin est 7 603,75 USD, soit 7,19 USD par contrat. À titre **strictement arithmétique**, appliquer simultanément 4 USD de frais et quatre ticks de sortie aux mêmes 1 058 contrats donnerait −1 918,25 USD. Ce n'est pas un backtest combiné : coûts, quantités, refus et opérations suivantes peuvent changer.

Le stress intraminute déjà rejoué donne +3 905,25 USD et un profit factor de 1,132 ; c'est une convention contrefactuelle sévère, pas une borne garantie du résultat. Le rejeu avec limites illustratives de 22 USD par jour, 44 USD par semaine et 5 % de drawdown produit 439 transactions et +1 398,50 USD, dont −216,25 USD en 2023. Il conserve 50 000 USD fictifs et 100 USD de risque théorique par opération, supérieur au plafond journalier de 22 USD : il ne représente pas un compte de 2 000 EUR. Détails et mécanismes dans [l'étude de risque](risque-ichimoku-2021-2023.md).

## Limites décisives

- Les archives Julia montrent une présélection à partir de nombreuses configurations déjà filtrées. Les 159 744 lignes conservées ne sont pas autant d'essais indépendants, et le nombre initial est inconnu. La période étudiée a déjà contribué aux choix : le résultat ne mesure pas un avantage non observé.
- Le rapprochement indicatif des 61 bougies candidates chevauchant des interruptions trouve au début 10 positions et 2 ordres, associés à 11 transactions distinctes ; il ne démontre ni 11 erreurs ni leur incidence. Quatorze liquidations tardives restent présentes. Le calendrier fixe à 22 h UTC, les lacunes et la disponibilité supposée à la clôture ne sont pas établis pour toutes les séances.
- Sur 1 060 565 minutes communes selon une règle de raccord candidate, 3 956 diffèrent sur au moins un champ OHLCV, y compris le volume ; cela ne signifie pas 3 956 erreurs de prix. Certains écarts peuvent provenir d'échéances différentes. Les rapprochements Databento vérifient des données et quelques fenêtres, pas les fills MES de l'ensemble du témoin.
- Les rapports ne remplacent ni un modèle de carnet et de remplissage, ni une validation prospective. Les années de recherche déjà vues ne doivent pas servir de test final indépendant.
