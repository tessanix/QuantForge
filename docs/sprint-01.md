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
