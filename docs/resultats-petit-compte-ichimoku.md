# Rejeux exploratoires — petit compte Ichimoku ES 53

## Portée et résultat principal

La grille de [ce protocole figé avant exécution](protocole-petit-compte-ichimoku.md) étudie les années 2021–2023 déjà observées. Elle ne démontre ni rentabilité future, ni aptitude à négocier avec 2 000 EUR. Le taux de 1,10 USD/EUR est fictif : 2 000 EUR correspondent ici à 2 200 USD. La grille comporte 27 combinaisons de capital, budget de risque et hypothèses de coûts/marge, plus trois scénarios distincts avec limites supplémentaires et un contrôle témoin. Aucune donnée 2026 n'a été utilisée.

Avec les hypothèses optimistes A et 2 200 USD initiaux, les budgets fixes de 22 USD et 44 USD refusent tous les signaux. Avec un budget fixe de 110 USD, le résultat devient positif mais le drawdown réalisé atteint environ 41 % de son sommet et le moteur sélectionne parfois deux MES. Avec les coûts stressés B, ce même budget conduit à une perte et à l'impossibilité de réserver ensuite la marge. Avec la marge hypothétique C de 3 000 USD par MES, le compte de 2 200 USD ne peut ouvrir aucun contrat. Ces résultats ne prouvent pas que les hypothèses A, B ou C correspondent à un courtier réel.

## Méthode et hypothèses

Chaque scénario rejoue tous les signaux accessibles au moteur sur le fichier local ES ; il ne redimensionne pas a posteriori les seuls 1 058 trades du témoin. Une réservation occupe le compte et peut modifier les signaux examinés. Les budgets de risque de 1 %, 2 % et 5 % sont calculés une seule fois sur le capital initial et restent fixes : ils ne suivent pas le solde. Les seuils sont des hypothèses de recherche, non une recommandation. Le moteur choisit ES ou MES automatiquement ; dans les 30 scénarios de cette grille, les transactions effectivement closes sont toutes en MES simulé.

En conséquence, si le compte baisse, le budget fixe représente une fraction plus élevée du solde restant ; ces scénarios ne simulent pas un risque recalculé à 1 %, 2 % ou 5 % de la valeur courante. Une réévaluation dynamique serait une variante distincte.

| Profil fictif | Marge MES / ES, USD par contrat | Frais aller-retour MES / ES, USD | Glissement de sortie |
| --- | --- | --- | --- |
| A : témoin | 1 000 / 10 000 | 1 / 4 | 1 tick |
| B : stress combiné | 1 000 / 10 000 | 4 / 16 | 4 ticks |
| C : marge renforcée | 3 000 / 30 000 | 1 / 4 | 1 tick |

Le prix ES est un proxy MES non vérifié, l'échéance locale et son ajustement sont inconnus, et la disponibilité des bougies est supposée à leur clôture. Les coûts d'entrée, spread réel, frais fixes, change, marge de maintenance, appels et liquidation du courtier ne sont pas modélisés. Les interruptions et liquidations tardives restent problématiques. La marge de 3 000 USD est un scénario de sensibilité, pas une exigence confirmée. Pour les limites supplémentaires, le regroupement journalier suit provisoirement la date UTC de liquidation, pas un calendrier de date de transaction CME vérifié.

Le témoin rejoué avec le binaire courant reproduit les événements, décisions, transactions, solde et ambiguïtés du rapport historique. Les 31 configurations ont été créées avant les rejeux, et les empreintes des données, du protocole et des binaires étaient identiques avant et après la campagne. Les quatre DLL actuelles ne sont pas pour autant les binaires historiques enregistrés dans le manifeste initial.

## Compte initial de 2 200 USD

Les mois et trimestres UTC comprennent toutes les périodes sans transaction. Un résultat nul avec zéro transaction n'est pas une stratégie rentable. Le drawdown est calculé après clôture des opérations, depuis le sommet du solde ; il exclut les pertes latentes intraminute et ne garantit pas la perte maximale.

| Scénario | Budget USD | Transactions | Signaux refusés | Net USD | Drawdown réalisé max. | Mois + / − / 0 | Trimestres + / − / 0 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| A, 1 % initial | 22 | 0 | 2 147 risque insuffisant | 0 | 0 % | 0 / 0 / 36 | 0 / 0 / 12 |
| A, 2 % initial | 44 | 0 | 2 147 risque insuffisant | 0 | 0 % | 0 / 0 / 36 | 0 / 0 / 12 |
| A, 5 % initial | 110 | 1 058 | 0 | +5 423,75 | 40,99 % | 22 / 14 / 0 | 9 / 3 / 0 |
| B, 5 % initial | 110 | 324 | 1 468 marge insuffisante | −1 232,25 | 60,93 % | 6 / 7 / 23 | 1 / 4 / 7 |
| C, 5 % initial | 110 | 0 | 2 147 marge insuffisante | 0 | 0 % | 0 / 0 / 36 | 0 / 0 / 12 |

Dans A à 5 %, 896 transactions portent un MES et 162 deux MES : la marge maximale réservée atteint 2 000 USD, hors frais et sans contrôle de marge de maintenance. L'exposition varie au fil du solde ; la multiplication d'un résultat à un contrat ne reproduit pas ce scénario. Dans B à 5 %, toutes les transactions closes sont à un MES ; la dernière est le 10 janvier 2022 et le solde final de 967,75 USD est inférieur à la marge fictive de 1 000 USD plus frais. Les 23 mois nuls reflètent principalement l'absence de capacité ultérieure, pas une stabilité des revenus.

Les profils B à 1 % et 2 % et C à 1 % et 2 % ont également zéro transaction. Les raisons exactes sont conservées dans la synthèse : en B le budget est insuffisant, en C la marge est insuffisante.

## Limites supplémentaires, scénarios distincts

Ces trois essais ajoutent une perte journalière fixe de 220 USD, une perte hebdomadaire fixe de 440 USD et un verrou persistant à 20 % de drawdown depuis le sommet. Ils ne garantissent pas la perte maximale et ne constituent pas une configuration validée. Les sorties de protection restent possibles après suspension.

| Scénario | Transactions | Net USD | Drawdown réalisé max. | Mois + / − / 0 | Verrou persistant |
| --- | ---: | ---: | ---: | ---: | --- |
| A, 2 200 USD, risque 110 USD | 38 | −327,25 | 17,83 % | 0 / 2 / 34 | 18 février 2021 |
| B, 2 200 USD, risque 110 USD | 19 | −402,25 | 19,87 % | 0 / 1 / 35 | 25 janvier 2021 |
| A, 5 500 USD, risque 110 USD | 372 | +331,00 | 20,80 % | 8 / 6 / 22 | 24 février 2022 |

Le verrou observe aussi la valeur latente aux clôtures de minute, tandis que le drawdown du tableau utilise les soldes après transaction : les deux mesures diffèrent. Après verrou, les entrées restent suspendues jusqu'à la fin du rejeu ; les mois nuls ne sont donc pas des mois de négociation neutres. Les positions peuvent encore sortir après le verrou.

À titre de comparaison pour une recherche future, le cas A à 5 500 USD avec risque fixe 55 USD (1 % initial, sans limites supplémentaires) prend 192 transactions, refuse 1 719 signaux pour risque insuffisant, affiche +733 USD et 7,96 % de drawdown réalisé, avec 15 mois positifs, 12 négatifs et 9 nuls. Cela décrit un autre compte et des hypothèses fictives ; ce n'est pas un scénario recommandé pour le capital de l'utilisateur.

## Traçabilité

La synthèse locale results/petit-compte-ichimoku-v1/synthese.json, SHA-256 `b9eed303065c93964fd7799ee10b482413a039e92ed00e8e948040988a9eee03`, contient les 31 scénarios, les 36 mois et 12 trimestres par scénario, les refus et les empreintes des rapports. Le manifeste data/petit-compte-ichimoku-v1/inputs.json, SHA-256 `63c2daa9e9a185e5e0bbd70924726eb9cd04b35b219c70166b50d6655bf26439`, conserve les configurations et empreintes d'entrée ; les scripts sont data/prepare-petit-compte-ichimoku-v1.cjs et data/run-petit-compte-ichimoku-v1.cjs. Données et rapports sont ignorés par Git et aucun témoin n'a été écrasé.

La conclusion raisonnable est de mettre ces essais de côté, puis de vérifier les marges, frais et conditions effectives du courtier et l'historique MES avant toute décision. La grille renseigne une sensibilité du modèle, pas la faisabilité ni le rendement d'un compte réel.
