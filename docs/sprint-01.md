# Sprint 1 — journal de coordination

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
