# Sprint 1 — journal de coordination

Les expériences ORB à fichiers disposent désormais du suffixe `--manifest ... --protocol ...` : entrées, cache mensuel requis, protocole, binaires et identité des sources locales sont contrôlés, sans écrasement du manifeste. Le suffixe avec protocole est également accepté pour Ichimoku ; l'ancien mode reste compatible. Les empreintes ne prouvent ni l'authenticité des sources ni la correspondance des binaires avec celles-ci.

Les commandes Ichimoku à fichiers acceptent désormais une option explicite de manifeste, sans écrasement, couvrant les entrées identifiées, binaires et sortie. Un test console synthétique couvre le rejeu diagnostique complet et le refus d'une source altérée. La capture ne prouve ni authenticité ni absence de modification transitoire ; Git, protocoles et commandes ORB ne sont pas automatiquement couverts. Les directions de recherche restent à arbitrer séparément.

Consolidation des fondations : un index thématique [docs/README.md](README.md) facilite l'accès sans modifier les protocoles et leurs empreintes. Des tests de bout en bout couvrent des commandes console et leurs refus. Un composant Infrastructure capture les empreintes des fichiers explicitement fournis ; il reste à raccorder aux expériences et ne garantit ni authenticité ni absence de modification concurrente. Aucun fichier historique n'a été supprimé ou fusionné physiquement.

Ce fichier est un journal chronologique : les tâches et limites formulées au présent dans les anciennes vagues décrivent l'état de leur époque. Pour reprendre le projet, consulter les dernières entrées du journal, la [mémoire de pilotage](pilotage.md), l'[analyse Ichimoku actuelle](decision-recherche-ichimoku-es53.md) et le [suivi des interruptions](suivi-interruptions-resolues.md). Les documents d'expérience et protocoles figés sont conservés pour la traçabilité.

## Vague 1
- DEV-001 et DEV-002 livrés. Instrument valide les identifiants, la devise et le pas. Candle valide OHLCV, intervalle et date de réception. Chronologie UTC, visibilité au moment de la réception. Revue QA complétée par des tests de décalage, instrument nul et échelon négatif.
- RISK-001 audité. Pour une entrée à 6 USD et ATR de 0,51 USD, le seuil théorique de 5,949 USD devient 5,94 USD au pas de 0,01 USD. Les 83 titres initiaux auraient exposé 5,8792 USD pour 5,50 USD autorisés. Correction testée, 76 titres après arrondi préalable. Champ tickSizeUsd obligatoire dans les scénarios.
- DATA-001 terminé au stade documentaire. Voir [étude des sources](sources-marche.md). Aucun abonnement ou jeu de données acquis.
- QA et revue indépendantes réalisées. Compilation sans avertissement, 30 tests réussis, deux exemples console vérifiés. SDK 11.0.101 utilisé en repli, cible net10.0, C# 14. La sonde LEAN est hors solution.

## File initiale avant vague 2
1. RISK-002 — réservation atomique du risque et du cash par identifiant de décision. Avec 500,90 USD disponibles, deux signaux concurrents de cinq actions à 100 USD et 0,90 USD de coûts ne doivent pas engager 1 001,80 USD. Tester doublon, annulation et exécution partielle. Actuellement chaque appel suppose une entrée déjà nette des réservations.
2. RISK-003 — expliquer les refus de taille nulle et interdire tout ordre associé. Vérifier les plafonds et la maximalité sur une grille de scénarios.
3. DATA-002 — identifiant de cotation stable et métadonnées datées. La revue a relevé que l’égalité de Instrument dépend du symbole et du pas. Ne pas utiliser ce record comme clé historique. Tester la continuité de l’ATR et du RVOL après renommage.
4. DEV-003 — horloge injectable, calendrier de séance et contrat de signal. QA — rejouer un retard de données et une clôture anticipée.
5. QUANT-001 — valider le protocole ORB et ses témoins avant la première exploitation de données réelles. Préserver la période finale.

## Vague 2 — intégration
- DEV-003 et QUANT-001 : horloge monotone New York/UTC, stratégie ORB, contrat de signal et rejeu synthétique. Les scénarios déterminent le calendrier et fournissent les statistiques passées. Les témoins et la validation historique restent à réaliser.
- RISK-002/003 : registre de séance verrouillé, refus motivés, détection des doublons, annulation et règlement différé. Réservation et exécution intégrale sont simultanées dans le scénario. Les exécutions partielles restent à traiter.
- DATA-002 : historique des correspondances datées testé séparément. Voir [protocole Alpaca](protocole-alpaca.md). Raccorder les identifiants stables au classement et vérifier la continuité des indicateurs.
- Revue : expiration à décision + 55 minutes et refus DuplicateDecision après rejeu. QA : 57 tests au total avec SDK 10.0.405, compilation sans avertissement. Deux rapports console identiques pour le scénario de démonstration.
- Suite : calculer ATR de Wilder et moyennes depuis un historique synthétique, comparer aux valeurs de référence, tester les témoins et le rapprochement LEAN. Avant le réel, ajouter les plafonds journaliers et hebdomadaires, les exécutions partielles, la persistance et la reprise.
## Vague 3 — terminée
Backtest CSV synthétique, indicateurs, limites cumulées, valorisation simultanée et métriques intégrés. [Protocole et résultats](historique-synthetique.md). 75 tests réussis, deux rapports JSON identiques, commandes précédentes rejouées. Les contrats de signal et de sortie sont séparés. Le modèle d’exécution intégrale reste dans SyntheticSession. Prochaine vérification : comparaison de référence LEAN, données journalières complètes et cotations fines avant validation historique.
## Vague 4 — consolidation et témoin LEAN
Référence locale wave-3-baseline. Séparation des projets, extraction du courtier simulé et du lecteur CSV, statistiques ORB indépendantes du scénario. 77 tests et rapport multi-séances inchangé. [Contrôle LEAN](lean-proof.md) sur une séance uniquement. Reste à étendre le rapprochement aux stops et refus de risque, et à contrôler les dépendances avant toute intégration.

## Vague 5 — préparation des données historiques

Un client Alpaca en lecture seule récupère des bougies minute SIP brutes, avec pagination, sans remappage de symbole et avec fin exclusive côté QuantForge. Les informations d’authentification proviennent de variables d’environnement et ne sont ni enregistrées ni journalisées. La réponse est une extraction brute, à contrôler avant usage. Tests HTTP simulés, aucun compte ni achat.

HistoricalMinuteBarValidator signale doublons, trous, incohérences OHLCV, intervalles et disponibilité. Une minute absente ne prouve pas une perte de données. Le calendrier et l’heure réelle de disponibilité restent à fournir par une source externe.

Le témoin [LEAN stop](lean-gap-review.md) et le test QuantForge donnent 2 195,50 USD après saut de prix, sur un scénario synthétique unique. Audit risque : le moteur actuel utilise cinq prix intrajournaliers, assimile 15 h 55 à la clôture et règle au prochain jour fourni sans calendrier vérifié. Avant backtest historique, intégrer OHLC journalier complet, flux minute ou cotations chronologiques, calendrier des séances et gestion des doublons simultanés.

Revue de code terminée. 86 tests réussis, build sans avertissement. Aucun appel réseau Alpaca réel, aucun achat et aucun ordre.

## Vague 6 — pilote historique

Rejeu minute intégré et testé sur fixture synthétique de mars 2023. Voir le README pour le script Paper et les limites. Aucun résultat historique acquis à ce stade. Prochaine étape après téléchargement autorisé, vérifier les 8 970 minutes régulières, les décisions et les coûts du rapport AAPL avant toute extension. Préserver 2026.

### Premier rejeu Alpaca vérifié

AAPL, mars 2023, SIP brut. Empreinte du téléchargement vérifiée, 17 410 bougies dont 8 970 en séance, 14 séances d’initialisation et 9 évaluées. Les 9 volumes relatifs sont compris entre 0,386 et 0,670 pour un seuil de 1. Les 24, 27 et 28 mars, la bougie initiale est aussi baissière. Aucune transaction, capital inchangé à 2 200 USD. La moyenne mobile inclut dans chaque fenêtre les 30 684 142 titres des cinq premières minutes du 17 mars. Conserver cette observation et les paramètres de référence. Étendre la période et l’univers avant toute conclusion économique. Aucun contrôle croisé auprès d’un second fournisseur. Rejeu hors ligne identique après mise en forme, 90 tests réussis.

## Vague 7 — premier portefeuille historique

Les quatre chantiers ont été intégrés. Voir [données](data-07.md), [décisions](decisions-07.md), [exécution](execution-07.md) et les commandes du README. Le rôle de revue a identifié un risque de franchissement artificiel par arrondi. Le rejeu annuel utilise les prix bruts pour les déclenchements et arrondit les exécutions. 105 tests réussis, deux rejeux annuels identiques, soldes rapprochés sur les 236 séances évaluées.

- 120 lots SIP bruts, 10 titres sur 250 séances en 2023, 971 400 bougies régulières attendues et contrôlées. 14 séances d’initialisation. Univers fixe biaisé en faveur de grandes valeurs technologiques survivantes. Aucun contrôle croisé indépendant du fournisseur.
- ORB V1 sans optimisation, 2 200 USD, 344 candidats armés, 251 franchissements observés, 178 entrées dont 144 stops et 34 liquidations programmées. Une entrée refusée faute de cash et 72 refus pour suspension.
- Brut +79,13 USD, coûts 154,47 USD, net −75,34 USD, solde 2 124,66 USD. Taux de réussite 18,54 %, profit factor 0,796. Perte moyenne de 0,42 USD par transaction. Stops au plus bas de minute, pas de glissement supplémentaire.
- Le 3 octobre 2023 à 09 h 37 à New York, 2 126,15 USD contre un pic de 2 238,70 USD, soit 5,027 % de baisse. Suspension maintenue jusqu’au terme du rejeu. Les sorties restent permises. Le drawdown maximal aux clôtures vaut 4,499 %. Les 62 événements de suspension signalent le verrou quotidiennement.
- Rapports locaux ignorés par Git dans results/orb-2023.json et results/orb-2023.manifest.json. Les résultats provisoires de sous-périodes ne font pas référence. Prochain contrôle proposé, comparer les hypothèses de sortie sur les mêmes données en préservant les paramètres et le jeu de validation 2026.

## Vague 8 — comparaison des coûts, sorties et entrées

35 portefeuilles distincts, mêmes données 2023. Build sans avertissement, 113 tests de la solution, 4 tests vendeurs et 7 tests de coûts réussis. Revue indépendante des totaux. Tests JavaScript des deux séries des 35 scénarios avec DOM simulé. Le rapport est généré localement, voir README.

- ORB V1 reproduit 178 transactions et −75,34 USD. Frais fixes 124,60 USD et proportionnels 29,87 USD. À transactions constantes le seuil moyen est 0,445 USD par aller-retour. Les rejeux complets sans frais et à 4 pb seuls atteignent +61,95 USD et +20,42 USD sur 248 transactions. Les 0,70 USD seuls conduisent à −74,21 USD sur 198 transactions.
- Les 24 combinaisons de sortie, convention du stop et glissement restent déficitaires aux coûts V1. La variante ATR 15 % avec vente au seuil hors gap et glissement nul perd 31,07 USD. Avec vente au creux elle perd 74,32 USD. Aucun candidat ne satisfait le protocole. Les trois variantes d'entrée sont déficitaires.
- La capacité partagée de trois candidats livre 350 signaux acheteurs et vendeurs contre 251 acheteurs seuls. L’emprunt et la rentabilité des ventes restent inconnus. Le mode portefeuille demeure acheteur exclusivement. Ne pas extrapoler à 2026.

## Vague 9 — bilan sur données 2023

13 portefeuilles isolés. 236 séances évaluées, 1 347 opérations en tout. Les 236 séances du témoin sont identiques à ORB V1. Recalcul indépendant des 7 496 signaux retenus des nouvelles familles. 130 tests dans la solution, 3 pour HoursStudy. Compilation sans avertissement. Vérification JavaScript des deux séries des 13 scénarios avec DOM simulé. Le rapport HTML est local.

| Règle de référence | Trades | Brut USD | Frais USD | Net USD | Suspension |
|---|---:|---:|---:|---:|---|
| ORB V1 | 178 | 79,13 | 154,47 | −75,34 | 3 octobre |
| VWAP 0,50 % | 88 | −19,30 | 75,40 | −94,70 | 10 mars |
| Repli EMA 9 | 69 | −47,76 | 58,82 | −106,58 | 28 février |

Toutes les variantes ont atteint le seuil de drawdown en séance. Contrôle complémentaire après essais sur les 24 séances communes du 24 janvier au 27 février inclus, avant le premier arrêt. Le témoin perd 27,57 USD, le VWAP 55,71 USD et le repli 99,48 USD. Les 13 résultats nets sont négatifs sur cette fenêtre. L’univers rétrospectif, la sortie au creux de minute et la courte durée active limitent les conclusions. Les signaux vendeurs et l’exécution hors séance restent exclus. Aucune optimisation sur 2026.

## Vague 10 — reprise des recherches Julia

Les trois revues statiques du chantier A sont terminées. Voir [l’audit](audit-julia-10.md) et les [fiches de reconstruction](strategies-julia-10.md) du chantier B en cours. Les sorties sauvegardées ne permettent pas de valider la rentabilité. Aucun rejeu effectué. Avant portage, confirmer les paramètres historiques et formaliser les sorties, puis tester la disponibilité temporelle et la comptabilité sur des scénarios synthétiques. Préserver 2026.
Première adaptation ES 53 sur données synthétiques, du CSV au signal et sorties testées séparément. Compilation sans avertissement, 149 tests réussis, validate et size conformes. Revue indépendante intégrée. Aucun rejeu historique ni branchement au courtier simulé.

## Vague 10 — futures, premiers composants synthétiques

FuturesRisk dimensionne ES et MES au pas de 0,25 point, valeurs hypothétiques respectives 12,50 et 1,25 USD par tick. La marge par contrat, les frais aller-retour et le glissement de sortie sont fournis par le scénario. La marge et la totalité des frais sont réservées sur le cash, le risque comprend la distance au stop, les frais et le glissement. La quantité entière utilise le risque maximal admissible. Aucun stop ne garantit la perte.

FuturesBroker orchestre une position ou un ordre à la fois. Une suspension annule l’entrée en attente et laisse agir les sorties. Le compte applique la variation de points multipliée par la valeur du tick et le nombre de contrats, moins frais et glissement. Les gaps peuvent rendre le solde négatif. L’événement distingue le prix avant glissement, le prix exécuté et le résultat net.

FuturesExecution emploie la limite pour les décalages positifs, et pour un décalage nul l’ouverture de la prochaine minute avec stop et cible déplacés de la même distance. Une entrée et une protection atteintes dans la même bougie sont ambiguës et interrompent le rejeu. Les événements sont disponibles à l’instant de décision après réception. Les ordres expirent à la borne exclue. Les exits arrondissent défavorablement au tick.

Ces composants restent un parcours synthétique à une seule position, avec entrée intégrale, sans spread ni exécutions partielles. Les tests de raccordement couvrent un gap et la suspension. Le raccordement au flux IchimokuIndicators, le calendrier, le journal complet, la valorisation latente et le rejeu complet restent à construire. Aucun historique ni étude de rentabilité exécuté. Revue indépendante risque et exécution effectuée et corrections intégrées.

## Chantier C — rejeu Ichimoku raccordé

IchimokuReplay.Run relie les indicateurs, les décisions et FuturesBroker sur un flux de IchimokuReplayMinute. Chaque minute fournit sa séance de référence terminée, son heure de liquidation UTC, une éventuelle pause prévue et l’ordre des extrêmes s’il est connu. Une liquidation ne peut changer pendant un engagement. Une référence manquante pendant une position provoque un refus explicite.

Le rapport conserve les signaux admis ou refusés, les événements reçus et les transactions avec contrat, quantité, prix exécutés et résultat net. BalanceUsd est le solde réalisé. EquityUsd estime la liquidation de la position finale après frais et glissement. Une réservation finale et HasOpenPosition exposent les engagements restants. Le budget de risque reste fixe en USD par opération. La marge de maintenance, les appels de marge, les changements d’échéance et les suspensions automatiques sur drawdown restent hors de ce premier raccordement.

La console accepte « ichimoku-replay configs/ichimoku-synthetic.json <minutes.json> ». Le fichier minutes est un tableau JSON de IchimokuReplayMinute, contenant des Candle et les informations du calendrier. Le CSV brut exige encore ce calendrier explicite avant conversion. Ne pas lancer un rejeu historique en supposant un calendrier ou un ordre intraminute.

Validation synthétique de la console, 1 173 minutes fictives, une transaction MES, solde final 50 036,50 USD à partir de 50 000 USD, aucun engagement final. Les fichiers de contrôle sont dans results/ichimoku-synthetic-input.json et results/ichimoku-synthetic-report.json, ignorés par Git. Configuration synthétique avec frais MES de 1 USD, glissement de sortie d’un tick et marge MES de 1 000 USD. Ces montants ne sont pas un barème de courtier.

Compilation sans avertissement et 164 tests réussis, avec dépendances déjà restaurées. Les exemples validate et size du README ont été rejoués avec succès. Revue indépendante de code et correction de la référence Tenkan manquante effectuées. Aucun historique réel ni code Julia exécuté.

## Chantier C — calendrier et échéances explicites

EsReplayCalendar vérifie exhaustivement les minutes contre les séances fournies et calcule une séance précédente après clôture. FuturesRollSchedule contrôle les segments documentés, leur disponibilité et l’absence d’engagement à une transition. Les indicateurs repartent de zéro et les transactions indiquent l’échéance associée. La commande ichimoku-csv raccorde le CSV UTC au calendrier et au manifeste.

Test console synthétique avec deux séances et deux contrats, sans transaction après réinitialisation. Compilation sans avertissement et 168 tests réussis. Revue indépendante de données et de code réalisée. Les valeurs de tick et hypothèses de coûts restent celles du modèle synthétique. Le répertoire D: de l’archive Julia est inaccessible dans cet environnement. Le CSV ES générique ne démontre ni les échéances, ni la méthode de raccord, ni les éventuels ajustements. Les documents de calendrier et de provenance par contrat restent nécessaires avant tout résultat historique. Aucun backtest historique ni programme Julia exécuté.

## Préparation historique ES — provenance et échantillon

Revue indépendante de l’archive, du calendrier et du moteur. L’ancien CSV Ichimoku ES 53 n’a pas été retrouvé. Le fichier disponible n’identifie ni échéance ni ajustement. Échantillon du 17 au 20 janvier 2023 préparé dans data, avec trois séances complètes selon les bornes supposées UTC et empreinte vérifiée. Le calendrier proposé reste à corroborer. Voir preparation-ichimoku-es.md pour les sources et les blocages. Aucun manifeste d’échéance fabriqué et aucun backtest historique lancé. Compilation réussie et 168 tests réussis, avec dépendances déjà restaurées. Exemples validate et size conformes.

## Rejeu historique exploratoire ES, 2021–2023

Commande : dotnet run --no-build --project src/QuantForge.Console -- ichimoku-csv-observed configs/ichimoku-synthetic.json data/ES-2021-2023.csv. Période du 4 janvier 2021 00 h UTC au 29 décembre 2023 23 h UTC, fin exclue. Les données, rapports et manifeste d’empreintes restent dans data et results, ignorés par Git. Commit de base effaa3f, code du rejeu local non commité.

| Mesure | Résultat |
|---|---:|
| Capital initial / final | 50 000 / 55 223,25 USD |
| Résultat net | +5 223,25 USD |
| Transactions closes | 1 058 |
| Gagnantes / perdantes | 605 / 453 |
| Profit factor sur résultats nets | 1,183 |
| Drawdown maximal après clôtures, réalisé seulement | 2,577 % |
| Positions finales / ordres en attente | 0 / 0 |

Par année de sortie, 2021 compte 318 transactions et +1 255,75 USD, 2022 en compte 357 et +2 184,25 USD, 2023 en compte 383 et +1 783,25 USD. 1 230 décisions ont été admises, dont 172 ordres expirés. Les sorties comprennent 460 stops, 447 objectifs, 137 liquidations programmées et 14 liquidations tardives. Les 63 minutes ambiguës recensées sont celles que le mode strict aurait rejetées. Cinq transactions entrent et sortent dans la même minute.

Hypothèses essentielles. Échéance inconnue, aucune détection des roulements, aucune réinitialisation aux changements de contrat et aucun coût de roulement. Tous les fills sont des MES simulés à partir des prix ES, sans vérification de leur base ni de leur liquidité. Capital fictif 50 000 USD, budget de risque 100 USD par opération, marge MES 1 000 USD, frais aller-retour 1 USD par contrat et glissement de sortie un tick de 1,25 USD. Les ordres sont exécutés intégralement, sans spread ni exécution partielle. Coûts totaux modélisés sur 1 058 contrats : 1 058 USD de frais et 1 322,50 USD de glissement. Ces montants ne sont pas un barème réel.

Le regroupement exploratoire utilise une coupure fixe 22 h UTC et les bougies disponibles pour construire le pivot de la dernière journée observée, même incomplète. Les trous ne sont pas interpolés. Toute rupture est signalée comme pause au calculateur d’indicateurs, ce qui ne certifie pas une fermeture de marché. L’extrait comporte 1 282 ruptures, dont 373 écarts de deux minutes entre timestamps et 121 écarts de 16 minutes. Certaines interruptions de 15 minutes sont cohérentes avec la pause supprimée par CME le 28 juin 2021, voir https://www.cmegroup.com/notices/electronic-trading/2021/06/20210621.html, mais les autres ne sont pas vérifiées. UTC et disponibilité à la fin de minute sont supposés.

Mode exploratoire : si entrée et stop sont touchés dans la même minute, stop prioritaire. Une cible intraminute touchée avant une entrée limite possible n’est prise que si l’entrée est à l’ouverture ou si la clôture confirme le franchissement après entrée. Les ajustements dynamiques commencent la minute suivante. Quand la minute de liquidation manque, la sortie est simulée à la première ouverture observée après cette heure, puis glissement et arrondi défavorable. Cette convention est une hypothèse ponctuellement prudente, pas une borne garantie du résultat portefeuille. Les cinq entrées et sorties dans la même minute sont datées à réception de la bougie, pas à l’instant réel.

Les pertes journalières, hebdomadaires et le drawdown ne suspendent pas automatiquement cette simulation. La marge de maintenance et les appels de marge ne sont pas modélisés. Les indicateurs et l’ATR corrigés diffèrent de l’ancien moteur Julia. Le CSV disponible n’a pas été identifié comme celui du backtest ES 53 d’origine. Ce résultat est un diagnostic historique exploratoire et ne démontre ni rentabilité future ni faisabilité réelle. L’année 2026 reste préservée.

Validation : compilation sans avertissement, 179 tests réussis, deux exemples console du README exécutés. Revue indépendante des règles de risque et d’exécution, puis correction pour que le mode prudent soit explicitement choisi par les commandes exploratoires et que le mode strict reste le défaut API.

## Sensibilité des coûts et des ambiguïtés

Sept rejeux de coûts fixés à l’avance conservent le témoin. Net entre +1 255,75 et +7 076,75 USD selon les hypothèses, avec changements de quantité dans deux scénarios. Un stress des 28 minutes ambiguës effectivement rencontrées dans son propre parcours clôture à l’extrême adverse et produit +3 905,25 USD sur 1 061 transactions. Cette hypothèse n’est pas une borne du résultat. Voir sensibilite-ichimoku-2021-2023.md pour les comparaisons, coûts, limites et empreintes. Revue indépendante et 183 tests réussis, build sans avertissement. Aucun compte réel, 2026 préservée.

## Risque Ichimoku — premier contrôle exploratoire

RiskLimits ajoute des limites journalière, hebdomadaire et de drawdown optionnelles. Valeur au close reçu avec frais et glissement de sortie projetés, annulation des entrées en attente, sorties de protection maintenues. Verrou manuel séparé. Les journaux riskEvents et riskSessions tracent transitions et dernière observation de séance. Date de liquidation UTC utilisée comme convention exploratoire, à remplacer par date fournie par un calendrier futures vérifié.

Rejeu sur 2021–2023 avec 22 USD/jour, 44 USD/semaine, drawdown 5 %, capital 50 000 USD et risque prévu 100 USD par opération. Témoin inchangé, 1 058 transactions et +5 223,25 USD. Avec limites, 439 transactions et +1 398,50 USD ; 1 224 signaux refusés par suspension, sans déclenchement de drawdown à 5 %. Les seuils de 22 et 44 USD illustrent 20 et 40 EUR à 1,10 USD/EUR. Ce scénario n’est pas calibré pour le capital cible de 2 000 EUR. Documentation, hypothèses et limites dans risque-ichimoku-2021-2023.md. Rapports et manifeste dans results, ignorés par Git. Aucune conclusion prospective.

Revue indépendante du risque et des signatures, corrections intégrées. Build et 188 tests réussis, avec avertissement NU1900 lié à l’accès indisponible à NuGet pour l’audit de vulnérabilités. Exemples validate et size conformes.

## Préparation de la comparaison Databento ES

La demande gratuite de coût et le comparateur OHLCV minute sont préparés pour ESH3 du 17 au 20 janvier 2023. Voir comparaison-databento-es.md. Le script Get-DatabentoQuote.ps1 lit la clé depuis la variable de processus ou utilisateur, sans la journaliser. La commande compare-es-data exige un CSV Databento en points et refuse les données non comparables. Les données fictives ont validé le rapprochement et une réponse HTTP simulée a validé les paramètres du devis.

Aucun coût propre au compte, droit individuel, téléchargement, comparaison réelle ou rejeu Databento obtenu. Les droits et le devis restent à vérifier une fois le compte disponible. Revue indépendante intégrée, compilation et 195 tests réussis, avec avertissement NU1900 lié à l’accès indisponible à NuGet pour l’audit de vulnérabilités.

## Comparaison Databento ES — résultats historiques

Le compte est désormais disponible. L’échantillon ESH3 de janvier 2023 et les fenêtres autour de trois roulements en 2021, 2022 et 2023 ont été comparés aux données locales. La correspondance avec deux contrats bruts successifs est forte ; une minute locale est absente dans les deux exports en décembre 2023 et quelques écarts de prix dépassent un tick. Les trois transitions observées et leurs limites sont détaillées dans comparaison-databento-es.md. Revue indépendante de la comparaison des contrats. Les données et rapports restent locaux. Aucun nouveau rejeu autour des roulements : calendrier et initialisation doivent être vérifiés. Les informations de la section de préparation ci-dessus décrivent son état initial.

Un rejeu comparatif strict a ensuite été effectué sur six séances complètes en juin 2022, avec le raccord ESM2–ESU2 choisi a posteriori et les coûts fictifs du témoin : les rapports des deux sources sont identiques, cinq transactions closes et +216,25 USD sur 50 000 USD fictifs. L’initialisation est rétablie au changement ; aucune position n’est transférée. Détails et réserves dans comparaison-databento-es.md. Ce diagnostic ne valide ni une règle de roulement connue en temps réel ni la rentabilité. La pause intrajournalière de mars 2021 n’est pas représentable par le calendrier strict actuel.

La reconstruction a révélé deux imports manquants du namespace de risque ; ils ont été corrigés et les rejeux relancés avec le code reconstruit, sans changement de rapport. Deux tests synthétiques couvrent le reset et la séance précédente au changement de contrat. Revue indépendante des changements, compilation et 197 tests réussis en mode séquentiel, deux exemples console vérifiés. En mode parallèle MSBuild a échoué sans diagnostic dans cet environnement.

Le calendrier strict accepte maintenant des pauses intrajournalières explicites sans diviser le pivot de séance précédente. Rejeu strict mars 2021 : sept séances et rapports locaux/Databento identiques, sept transactions et +30,50 USD fictifs, raccord sélectionné a posteriori. Deux fenêtres complètes distinctes de décembre 2023 sont également identiques entre sources ; les lacunes empêchent un rejeu strict continu autour du raccord. Hypothèses, coûts et anomalies dans comparaison-databento-es.md. Revue indépendante, build et 203 tests réussis en mode séquentiel, exemples console vérifiés ; le rejeu de juin 2022 est inchangé.

## Reconstruction ES et format de données commun

Le cadre de recherche et le témoin sont consignés dans protocole-validation-ichimoku.md ; les seuils financiers finaux restent ouverts et 2026 est préservée. Treize contrats ES Databento 2021–2023 ont été acquis et normalisés par échéance dans un premier format OHLCV commun, avec audit indépendant ; détail, devis, comparaison au local et limites dans reconstruction-es-2021-2023.md. Le lecteur v1 est raccordé au rejeu strict Ichimoku ES et retrouve le rapport de mars 2021. Les autres stratégies et la validation automatique des manifestes restent à raccorder. Le calendrier CME complet, les exceptions et les lacunes ne sont pas encore vérifiés : aucun résultat de backtest complet reconstruit n’est revendiqué. Voir format-donnees-backtest.md.

Sur dix séances de juin 2022, les rapports v1 local et Databento sont identiques : six transactions et +154 USD fictifs. Le diagnostic d’une divergence de septembre 2023 confirme une forte correspondance locale avec ESU3 pendant une séance pour laquelle la règle candidate sélectionne ESZ3 ; la règle n’a pas été modifiée après constat. Cela ne démontre ni la cause de tous les écarts ni le choix local pour les autres périodes.

Revue indépendante du lecteur, du raccord et des données ; build et 222 tests réussis en mode séquentiel, avec deux exemples console vérifiés. Les comparaisons de sept séances en mars 2021 et dix séances en juin 2022 ne remplacent pas le rejeu complet qui reste bloqué par le calendrier et les lacunes.

Audit calendrier et statuts 2021–2023 : 13 fichiers `status` contrôlés, 392 minutes sans bougie sur interruptions courtes avec dernier statut reçu `Trading`, sans preuve générale de la cause. Un extrait `trades` montre une minute ouverte sans transaction dans le flux et un autre explique par la réception fournisseur une bougie de frontière de fermeture. La séance réduite Good Friday 2023 ferme avant l’heure de liquidation du témoin et comporte 18 minutes sans bougie. Détails et sources dans audit-calendrier-es-2021-2023.md. Aucune interpolation ni suppression silencieuse ; pas de rejeu complet ni modification du protocole figé.

Variante diagnostique séparée définie et testée : liquidation anticipée bornée par la clôture vérifiée, minutes sans bougie déclarées uniquement avec hypothèses et statut contrôlé, reset des indicateurs à plat, refus avec engagement actif. Sur deux séances Good Friday 2023, 18 minutes et 17 resets, aucun signal ni transaction ; résultat conditionnel sans conclusion économique. Le candidat de 755 séances et le préflight révèlent des dates de transaction non vérifiées et des transitions intraminute : le backtest complet reste bloqué. Détails et preuves dans suivi-variante-seances-lacunes.md ; recoupements complémentaires 2021–2023 et 2022 dans calendrier-cme-sources-2021-2023.md et calendrier-cme-sources-2022.md.

Revue indépendante du calendrier et des changements, contrôles console de preuves valides et invalides, compilation et 279 tests réussis en mode séquentiel ; deux exemples du README vérifiés. Le rapport strict de mars 2021 reste identique octet pour octet. La complétude, l’origine déclarée des statuts et le rattachement du fichier OHLCV à son manifeste ne sont pas prouvés par ces contrôles.

Une analyse ultérieure identifie 61 bougies candidates chevauchant des interruptions intraminute ; le témoin avait une position ou un ordre au début de 12 d’entre elles, et les deux rejeux de juin 2022 en comportent une avec position ouverte. Ces rapports sont conservés, mais leurs exécutions ne sont pas validées par l’ancien moteur. Un extrait `trades` ES du 10 juin montre un franchissement de cible avant l’arrêt sans prouver un fill MES. Détails et variantes dans audit-interruptions-intraminute.md.

Le diagnostic vérifie maintenant les statuts aux frontières, refuse les interruptions imprévues et interdit de franchir une pause avec engagement actif. Le rejeu de juin est effectivement refusé sur la suspension du 10 juin ; Good Friday reste exécutable sans transaction. Les statistiques des 13 contrats ne permettent pas d'attribuer automatiquement les dates CME : 753 des 755 plages candidates comportent plusieurs dates de référence. À cette étape, le raccord vérifiable du CSV à ses échéances et les sources de calendrier restaient ouverts ; aucun résultat complet validé n'a été produit. Voir calendrier-cme-statistiques.md et audit-interruptions-intraminute.md.

Un contrôle spécialisé relie maintenant le CSV de rejeu ES Databento aux sources et partitions, aux contrats du roulement et aux identifiants des statuts ; la nouvelle commande diagnostique l'applique avant le rejeu. Les échantillons de juin 2022 et Good Friday 2023 sont cohérents, sous hypothèse d'authenticité et de complétude. Un classificateur synthétique séparé définit les interruptions résolues, mais reste à raccorder et à vérifier avec le compte ; le cas réel du 10 juin est refusé pour ordre incertain. L'avis CME du 21 juin 2021 établit la suppression de la pause quotidienne ES/MES à partir du 28 juin ; d'autres dates et horaires restent ouverts. Détails et sources dans dates-cme-recherche.md et audit-interruptions-intraminute.md. Aucun backtest complet n'a été revendiqué.

La commande séparée `ichimoku-csv-v1-resolved` raccorde maintenant les preuves des interruptions au rejeu et refuse les engagements actifs avant traitement. Tests synthétiques à plat, avec ordre ou position et sur les frontières ; essais console positif et négatif. Good Friday reste sans transaction et le cas de juin 2022 reste refusé par le contrôle conservateur. Sources CME supplémentaires et limites dans dates-cme-recherche-complement.md ; état et hypothèses dans suivi-interruptions-resolues.md. Les dates de transaction et horaires manquants empêchent toujours de qualifier un historique complet.

La variante séparée `ichimoku-csv-v1-equal-events`, figée après observation, reconnaît sous conditions certaines répétitions et heures d'événement égales. Sur juin 2022 elle dépasse le refus du préstatut mais s'arrête sur la position active du 10 juin ; aucune position n'est effacée. Une trace bornée avant 12:30 confirme, pour ce rejeu hypothétique, stop 4 030,25 et cible 4 002,75 ; un contrôle indépendant trouve un franchissement ES de la cible avant l'arrêt selon les deux horloges, sans preuve de fill MES. Le calendrier complet et les cas d'engagement restent ouverts. Voir diagnostic-position-esm2-20220610.md, variante-statuts-horloge-egale.md et contrat-calendrier-blocs-feries-diagnostic.md. Compilation et 347 tests réussis, deux exemples console et témoin strict vérifiés ; aucune performance complète n'est produite.

Analyse de décision à partir du témoin existant : 605 gagnantes sur 1 058, +4,94 USD nets par opération sous hypothèses, 24 mois positifs sur 36 et environ 275 jours sous un sommet réalisé. La marge de coûts est étroite ; une séquence de 11 pertes totalise −841 USD simulés. Proposition de limiter l'effort suivant à la vérification des coûts et de la capacité du capital avant toute reconstruction exhaustive. Détail, réserves et sources dans decision-recherche-ichimoku-es53.md ; aucune validation prospective ni modification du témoin.

Étude petit compte mise de côté : 27 scénarios coûts/marges/capitals/risque, trois contrôles avec limites et un témoin de parité ; [protocole](protocole-petit-compte-ichimoku.md) figé et [résultats](resultats-petit-compte-ichimoku.md) relus indépendamment. Les fichiers détaillés sont locaux sous data/ et results/, ignorés par Git ; leurs empreintes sont documentées, ils doivent être conservés séparément. La grille ne valide ni un courtier ni un scénario réel. Une [étude des instruments et courtiers](etude-instruments-courtiers.md) compare les pistes sans utiliser 2026 pour les performances. La [revue d'architecture](revue-architecture-etat.md) préconise des tests CLI, une orchestration plus claire et des manifestes ; aucune suppression de code ou de document n'a été démontrée sûre. README et fiches historiques ont été clarifiés.

## Recherche ORB hebdomadaire — rejeu exploratoire

Le [protocole](proposition-recherche-orb-hebdomadaire.md) est figé avant tout nouveau rejeu ; son empreinte SHA-256 est `F95A15BDE202DE2A13DCB125B7600DA49C208D1CB4023581968B1D29C9EE963F`. La variante `firstSessionOfWeekOnly` de `configs/backtest-2023-weekly.json` limite les nouvelles entrées à la première séance de chaque semaine, avec le plafond inchangé de trois candidats. Les témoins sont ORB quotidien et cash. 2023 est déjà exposée et 2026 reste réservée.

Les [résultats exploratoires](resultats-orb-frequence-2023.md) donnent -75,340016 USD pour le quotidien, -37,835128 USD pour l’hebdomadaire et 0 USD pour cash, sur 2 200 USD initiaux et sous frais simulés. Les 236 séances du témoin quotidien sont identiques au rapport existant. Le quotidien est suspendu par drawdown à partir du 3 octobre ; la variante hebdomadaire ne l’est pas. L’univers rétrospectif, les exécutions simulées et l’année 2023 déjà exposée limitent l’interprétation : aucune rentabilité future n’est établie.

## ORB protection V1 et préparation ICT

Variante exploratoire quotidienne inspirée d’une protection Ichimoku : cible 1R et relèvement après quasi-contact, selon le [protocole](protocole-orb-protection-v1.md) et ses [précisions](precision-orb-protection-v1.md). Le témoin quotidien reproduit ses 236 séances. Sur 2023 déjà utilisé en recherche, la variante perd 106,01 USD après frais hypothétiques, contre 75,34 USD pour le témoin ; suspension persistante à partir du 16 mai. Cash sans intérêts ni frais : zéro. Aucun résultat n’est prospectif. Voir [l’analyse](resultats-orb-protection-2023.md).

La variante hebdomadaire est mise de côté. Le portage ICT démarre par un biais journalier causal sur exemples synthétiques, avec facteur 1,7 hypothétique et calendrier à la charge de l’appelant : [état et limites](ict-biais-causal.md). La stratégie ICT complète et son backtest ne sont pas réalisés. La fuite de données futures du code Julia interdit d’interpréter ses performances comme référence fiable.
## Reconstruction causale ICT et switch de drawdown

Poursuite sur exemples synthétiques : agrégateur M1 vers M5, true range et ATR M5 causaux, pivots confirmés, décision ICT à agrégats fournis et compte futures ICT avec stop, cible, marge, frais et glissement. Les données non reçues, incompatibles avec le tick, lacunaires ou ambiguës sont refusées selon le contrat de chaque brique ; les conventions de disponibilité et les limites sont décrites dans [la préparation ICT](preparation-ict-causal.md). Les classes ne constituent pas encore un flux historique complet : calendrier, agrégats de séance et semaine, roulement et raccordement restent à établir. Aucun backtest ICT revendiqué.

Le switch explicite drawdownLimitEnabled est activé par défaut dans les options ORB et les limites futures ; false ne supprime pas les limites journalières/hebdomadaires ni les sorties de protection. La [configuration ORB de comparaison](../configs/backtest-2023-no-drawdown.json) est préparée mais aucun rejeu comparatif supplémentaire ne lui est attribué. Le broker ICT préparatoire peut recevoir un moniteur ; sans limites explicites, aucun moniteur ne fonctionne. Les pertes intraminute entre observations peuvent échapper au contrôle et les coûts restent hypothétiques.
## Pilote ICT ESH3 — comparaison du verrou de drawdown

Le [protocole figé](protocole-ict-causal-v1.md) compare deux scénarios identiques sauf verrou de drawdown, sur une semaine de préparation et cinq séances ESH3 en février 2023. Le calendrier demeure hypothétique, les statuts font seulement un précontrôle rétrospectif sous couverture supposée et les fills MES sont simulés à partir des prix ES. Le flux ICT, les agrégats, le compte, les statuts, la console et les manifestes ont été raccordés et relus indépendamment.

Les deux rapports sont complets et identiques : 74 signaux refusés pour budget de risque insuffisant, aucune transaction, solde 2 200 USD, aucun verrou déclenché. La plus petite distance implique un risque MES théorique de 48,50 USD avec frais et glissement supposés, contre un budget de 22 USD. Les signaux répétés ne sont pas 74 transactions indépendantes. Cette comparaison ne mesure pas l’effet du verrou et ne valide pas la stratégie. Détails et empreintes dans [le bilan](resultats-ict-pilote-esh3.md). Compilation réussie, 499 tests réussis, deux exemples console vérifiés ; pas de compte réel.
## Pilote ICT — risque assoupli à capital constant

À la demande de l’utilisateur, nouvelle comparaison post-observation avec capital 2 200 USD, risque théorique maximal 55 USD par opération, pertes journalière/hebdomadaire 110/220 USD et drawdown 5 %, les autres hypothèses conservées. Le [protocole](protocole-ict-risque-assoupli-v1.md) a été figé avant rejeu ; ce scénario est distinct du témoin à 22 USD et représente un risque élevé pour ce capital.

Les deux rapports complets, avec et sans verrou, sont identiques : une transaction vendeuse MES simulée, +6,50 USD nets, 63 refus pour risque insuffisant, solde final 2 206,50 USD et drawdown maximal observé 52,50 USD (2,33 % du sommet). Aucun verrou ne se déclenche ; cette semaine et cette transaction ne permettent pas de mesurer son effet ni de conclure à une rentabilité. Coûts et marge sont hypothétiques ; le calendrier est rétrospectif/hypothétique et le prix ES sert de proxy MES. [Bilan et empreintes](resultats-ict-risque-assoupli-v1.md). Compilation, 499 tests et deux exemples console vérifiés ; résultats antérieurs conservés.
## Pilote ICT ESM3 — second bloc séparé

La console ICT accepte explicitement ESM3 et vérifie son identité, sa partition et ses statuts ; le comportement ESH3 par défaut est conservé. Un [second protocole](protocole-ict-esm3-risque55-v1.md) a été figé avant son rejeu : cinq séances d’amorçage puis neuf séances diagnostiques entre le 19 mars et le 6 avril 2023, dernière semaine partielle, calendrier hypothétique et compte distinct de celui du pilote ESH3. Les paramètres à risque 55 USD sont inchangés.

Avec verrou de drawdown : une transaction, solde 2 170,25 USD et drawdown maximal observé 131,25 USD ; verrou déclenché le 28 mars puis persistant. Sans verrou : cinq transactions, solde 2 237,50 USD et drawdown maximal observé 154,75 USD. Les parcours divergent et ces résultats courts, postérieurs à une sélection de recherche, ne valident ni rentabilité ni avantage du verrou. Une première paire de rapports a été conservée ; les deux rejeux ont été répétés à l’identique après recompilation pour rattacher les binaires à la source dont seule l’aide console avait changé. Les rapports répétés sont identiques aux premiers. [Bilan et empreintes](resultats-ict-esm3-risque55-v1.md). Compilation, 502 tests et deux exemples console vérifiés.