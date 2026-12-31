# Pilote exploratoire ICT ESH3 — verrou de drawdown activé ou désactivé

## Périmètre et résultat

Le [protocole figé](protocole-ict-causal-v1.md) compare deux portefeuilles qui diffèrent uniquement par le verrou persistant de drawdown. Les deux rejeux sont complets sur dix séances ESH3 : cinq séances d’amorçage du 29 janvier 23 h UTC au 3 février 2023 22 h UTC, puis cinq séances de pilote du 5 février 23 h au 10 février 22 h UTC. Le calendrier de transaction est une reconstruction rétrospective **hypothétique**, et non un calendrier CME définitivement établi.

| Mesure | Verrou activé | Verrou désactivé |
| --- | ---: | ---: |
| Capital initial / final simulé | 2 200 / 2 200 USD | 2 200 / 2 200 USD |
| Signaux issus du moteur | 74 | 74 |
| Entrées refusées pour budget de risque | 74 | 74 |
| Transactions exécutées | 0 | 0 |
| Frais de transaction déduits | 0 USD | 0 USD |
| Résultat net simulé | 0 USD | 0 USD |
| Drawdown observé | 0 USD | 0 USD |
| Positions ou ordres en fin de rejeu | Aucun | Aucun |

Les deux rapports sont identiques octet pour octet ; leurs décisions, événements, séances et événements de risque concordent. Les dix séances de chaque rapport terminent au solde et à la valeur de 2 200 USD. Les dix événements de risque sont les ouvertures de séance : aucun ne porte de motif de suspension. Il ne faut donc pas en déduire que le verrou de drawdown est sans effet : **il n’a jamais eu l’occasion d’intervenir** dans ce pilote.

## Refus et dimensionnement

Les 74 signaux apparaissent durant les cinq séances pilotes : 19 le 6 février, 12 le 7, 2 le 8, 32 le 9 et 9 le 10. Tous donnent un événement `InsufficientRiskBudget`, une minute après la décision, sans ordre exécuté ni frais ; les 74 événements concordent un à un avec ces signaux. Le moteur classe 14 signaux acheteurs et 60 vendeurs, avec 22 objectifs de 1R et 52 de 3R. Un refus ne consomme pas la fenêtre : des signaux successifs proches peuvent correspondre à un même contexte de marché et ne sont pas 74 occasions indépendantes.

Le budget maximal théorique est de 22 USD par opération. Pour un MES, le risque du dimensionnement est la distance au stop en points multipliée par 5 USD, plus 1,25 USD de glissement de sortie supposé et 1 USD de frais aller-retour. La borne algébrique est donc 3,95 points ; avec un tick de 0,25 point, la plus grande distance admissible est **3,75 points**. La plus petite distance des signaux observés est de **9,25 points**, soit un risque théorique minimal de **48,50 USD** pour un MES selon ces mêmes hypothèses. Les autres distances vont jusqu’à 50,75 points. Ces montants incluent les frais et le glissement indiqués, mais ne bornent pas une perte en cas de gap ou de remplissage imparfait.

La contrainte est donc le budget de risque, dans ce modèle précis. Ce calcul est descriptif : il ne recommande pas de prendre 48,50 USD de risque et ne prouve pas qu’un courtier permettrait de négocier dans ces conditions. Les coûts, marges et disponibilités de marché restent hypothétiques.

## Décisions et limites

Les rapports contiennent chacun 1 593 enregistrements de décision : 74 signaux, 365 `ContextUnavailable`, 863 `OutsideWindow`, 170 `BiasTrendMismatch`, 115 `H4Condition`, 4 `BreakoutMissing` et 2 `NoTarget`. Ces compteurs décrivent les évaluations enregistrées, y compris l’amorçage et les refus hors fenêtre ; ils ne sont pas un nombre de transactions. Les deux semaines et dix séances du calendrier sont représentées, mais seule la seconde semaine constitue le pilote avec références hebdomadaires disponibles.

La partition est celle d’ESH3 normalisée à partir de Databento ; le contrôle des statuts est un **précontrôle rétrospectif**, avec une couverture supposée complète. Les empreintes assurent la cohérence locale des fichiers, sans prouver leur authenticité ou leur exhaustivité. La disponibilité des bougies à leur clôture est supposée. Le moteur utilise les prix ES comme proxy de fills MES ; spread, liquidité réelle, priorité, glissement d’entrée, coûts fixes, appels de marge, droits et fiscalité ne sont pas établis. La liquidation expérimentale à 16 h 45 New York diffère de la règle Julia historique ; les touches simultanées d’ordre inconnu sont refusées. Aucune position n’ayant été ouverte ici, le pilote n’a pas exercé les sorties historiques ni le verrou en situation de marché.

La période est très courte et les années 2021–2023 ont déjà été vues ; aucun résultat n’est indépendant ni prospectif. Les signaux ICT dérivent d’une reconstruction causale distincte du moteur Julia qui comportait une fuite de données futures et un ATR erroné. Le résultat zéro ne démontre ni rentabilité ni absence de rentabilité de la stratégie : il indique qu’aucun des signaux de ce pilote n’entrait dans le budget fixé.

## Traçabilité locale

Rapports et manifestes restent dans `results/`, hors Git. Les manifestes identifient les configurations, calendrier, données, statuts, protocole, assemblages et instantané de source ; ils ne prouvent pas que les binaires ont été compilés depuis les sources inventoriées. Les deux instantanés de source concordent. Le protocole est conservé sans modification après rejeu.

| Fichier | SHA-256 |
| --- | --- |
| `results/ict-esh3-drawdown-on-v1.json` | `16AFDE17A12FC5DC0BDB193407473F5CF49379A2E2C67F01C81AD9AABEA8BD95` |
| `results/ict-esh3-drawdown-off-v1.json` | `16AFDE17A12FC5DC0BDB193407473F5CF49379A2E2C67F01C81AD9AABEA8BD95` |
| `results/ict-esh3-drawdown-on-v1.manifest.json` | `125F89B3C93DCAF5D21C4B7E50F610CC77FFA6B56B930CD595A530C5AF1FBA38` |
| `results/ict-esh3-drawdown-off-v1.manifest.json` | `7B5E1AB920DDF34EA60DFA112BEB08EA0521FED72198E80BD2B34E75481DDDC4` |
| `configs/ict-pilot-drawdown-on.json` | `93140090D1F549079C78DBCFB7DA769B328B9E65919E372EF8428DFE84F5F54A` |
| `configs/ict-pilot-drawdown-off.json` | `69A28D5918EEEB194F43D0A8C5818D09F425CD28E45C3DE2D9E6F7E7C7B33BA1` |
| `configs/ict-esh3-pilot-sessions.json` | `3EEEF26CA093AB035C3FE1B87F3FCF5B8E0F18B193AA9ACCFC01D01447E16913` |
| `docs/protocole-ict-causal-v1.md` | `3A7087106980F7723A1F8A05E315325915DA7B3A0BE95FDCED9A0B529DBCE80A` |