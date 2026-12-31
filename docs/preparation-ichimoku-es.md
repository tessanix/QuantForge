# Préparation du premier rejeu historique ES 53

**Document d'étape historique.** Cette fiche conserve les constats et questions de la préparation initiale ; certaines formulations ci-dessous décrivent l'état de cette époque. Des rejeux exploratoires, des limites de risque et des données Databento ont depuis été ajoutés. Pour l'état actuel et les réserves, consulter le [suivi du projet](sprint-01.md), la [reconstruction ES](reconstruction-es-2021-2023.md) et l'[analyse de décision](decision-recherche-ichimoku-es53.md).

## Données retrouvées

Le fichier du scénario Ichimoku ES 53 nommé ES_1m_2013-02-04_05-27__2025-04-28_20-59.csv dans Tessan_Ichimoku_strategy/src/no_weights_method/MultiProcessMain.jl n’a pas été retrouvé. Le fichier disponible processed_ES_1m_2013-01-04_21-11__2025-09-26_21-11.csv est cité par le moteur ICT. Aucun lien établissant l’identité des deux séries n’a été retrouvé. Un échantillon de ce fichier ne peut pas démontrer la reproduction de l’essai historique ES 53.

L’export avant prétraitement dans market_data/ES/not_processed contient OHLCV et dates, sans échéance ni méthode de raccord. Les références à continuous_absolute concernent RTY. Les recherches dans les sources Julia, JSON et cellules source des notebooks ne documentent pas l’ajustement d’ES.

## Échantillon exploratoire

L’extraction ciblée data/ES-20230117-19-sample.csv est exclue de Git. Elle couvre les séances débutant les 17, 18 et 19 janvier 2023 à 23 h UTC et se terminant à 22 h le lendemain, fin exclue. Chaque séance comprend 1 380 minutes continues, soit 4 140 lignes de données, sans minute manquante ou dupliquée selon le contrôle des horodatages. Taille 236 263 octets, SHA-256 7e8181612f1981ed9871e7f4ac8fc58c6fe2bc67db7df5f7ca2e4297eaf5cab5. L’archive d’origine est inchangée.

Le projet de calendrier configs/ichimoku-es-sessions-draft.json reprend ces bornes et la liquidation fixe 20 h 40 UTC. Il repose sur l’hypothèse UTC et sur la présence des minutes, qui ne prouvent ni l’exhaustivité des séances ni l’exactitude du calendrier historique. Le 16 janvier est identifié comme férié dans un [avis CME daté de décembre 2022](https://www.cmegroup.com/notices/market-regulation/2022/12/MSN12-13-22HolidayProcessingLargeTrader2023.pdf). Les [spécifications CME actuelles](https://www.cmegroup.com/markets/equities/sp/e-mini-sandp500/specs) corroborent les horaires habituels. Une source historique datée pour les bornes précises reste à obtenir.

## Points à résoudre avant le rejeu

1. Retrouver la provenance du fichier utilisé pour ES 53. Pour le fichier disponible, identifier les contrats présents, les dates de changement et la méthode d’ajustement auprès du fournisseur ou de la plateforme. Ne pas attribuer une échéance en fonction de la seule date.
2. Vérifier indépendamment le calendrier du segment choisi, les droits d’usage et l’intégrité du fichier. Produire un manifeste reliant les empreintes des données, du calendrier, des échéances, de la configuration et de la version du code.
3. Le moteur peut choisir MES sur les prix et les exécutions ES. L’égalité des prix et des exécutions est une hypothèse non vérifiée. MES a été lancé en mai 2019, selon [CME Group](https://www.cmegroup.com/notices/ser/2019/04/SER-8360.html). Interdire sa sélection sur toute période antérieure et caractériser le spread et la liquidité avant d’interpréter un résultat MES.
4. Les limites de perte journalière, hebdomadaire et de drawdown ne déclenchent pas encore de suspension automatique dans IchimokuReplay. La marge de maintenance, les appels de marge et les prix de roulement sont aussi absents. Définir les conventions et tester les sorties de protection avant de qualifier un portefeuille de contrôlé.
5. La disponibilité des bougies à la clôture, le traitement des minutes absentes, les frais et le glissement doivent rester explicites. Le moteur interrompt le rejeu sur des ambiguïtés intraminute. Conserver 2026 pour la validation hors échantillon.

La commande ichimoku-csv exige un CSV correspondant exactement aux séances fournies et un manifeste d’échéances. Aucun manifeste n’a été fabriqué pour cet échantillon. Les coûts de configs/ichimoku-synthetic.json sont fictifs. L’échantillon est trop court pour conclure à une rentabilité. Aucun backtest historique n’a été lancé.

## Source alternative envisagée

Le propriétaire indique que l’export a probablement été effectué avec Quantower connecté à Rithmic. La documentation Quantower confirme la possibilité d’exporter les données d’une connexion vers CSV et décrit plusieurs méthodes de changement de contrat. Elle ne permet pas de retrouver le symbole choisi ou l’ajustement appliqué à cet export précis. Voir https://help.quantower.com/quantower/miscellaneous-panels/history-exporter et https://help.quantower.com/quantower/miscellaneous-panels/futures-rollover.

La documentation Alpaca consultée décrit les données historiques sur actions, options et crypto, sans documenter ES/MES futures. Ne pas considérer SPY comme identique à ES 53. Voir https://docs.alpaca.markets/us/v1.1/docs/about-market-data-api et https://alpaca.markets/sdks/python/market_data.html.

Databento publie une offre historique CME GLBX.MDP3 avec identifiants de contrats, définitions, trades et OHLCV minute. Les coûts et droits précis du compte restent à vérifier avant acquisition, ainsi que l’accès aux contrats ES/MES expirés de la période choisie. Voir https://databento.com/datasets/GLBX.MDP3 et https://databento.com/futures. L’offre historique à l’usage indique 16 ans ou plus de couverture L0, mais la disponibilité varie selon le schéma.

Proposition : évaluer en premier un contrat ES identifié, sur la fenêtre exploratoire janvier 2023, avec marge de mise en route, sans utilisation de 2026. Vérifier l’heure de début et de réception, le type de données, les métadonnées de contrat et les éventuels ajustements. Comparer les OHLCV à l’extrait local sans supposer que les deux séries représentent le même contrat. Le coût exact, les droits de stockage et l’accès du compte doivent être établis avant toute demande payante. Les traces fines nécessaires à la chronologie intraminute peuvent exiger des données distinctes des barres minute. Aucun téléchargement réalisé.
