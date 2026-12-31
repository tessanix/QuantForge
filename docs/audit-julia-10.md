# Vague 10 — Audit statique de l’archive Julia

Le chantier A porte sur la validité des mesures historiques. Les chiffres ci-dessous servent à identifier les essais. Aucun rendement corrigé ni résultat prospectif n’est disponible. Les [fiches du chantier B](strategies-julia-10.md) distinguent les règles observées des contrôles à construire.

Les chemins partent de `D:\Codes\Backtest_Trading_julia`. I désigne `ICT_strategy/src`, T désigne `Tessan_Ichimoku_strategy/src` et N désigne `T/no_weights_method`. Les lignes se rapportent aux sources consultées, dont l’identité avec les versions exécutées en 2025 reste à établir. Les cellules sont comptées depuis zéro.

## Disponibilité des informations

**Critique pour ICT.** Le chemin actif agrège les minutes à New York. Une séance commençant lundi à 18 h reçoit l’étiquette lundi à minuit. Avec des données jusqu’au mardi soir, la recherche à 10 h mardi trouve mardi minuit puis recule d’une ligne. Elle lit alors le bloc commencé lundi soir, qui contient déjà le reste de mardi jusqu’à la coupure de 18 h. La clôture et les extrêmes alimentent le biais directionnel et les deux objectifs. Tronquer le fichier avant mardi soir peut aussi changer la ligne choisie. Le bloc H4 en formation est, lui, borné à la bougie courante.

Sources I, `MultiProcessMain.jl` 166–179, `InputDataProcessing.jl` 149 et 246–277, `DataStructures.jl` 56, `BacktestRunner.jl` 181–207, `EntryManager.jl` 114–151, 209–244, 325 et 354.

**Autres écarts de calendrier.** La clé hebdomadaire ICT associe année civile et numéro de semaine ISO. Dimanche après 18 h et lundi peuvent se retrouver dans deux groupes malgré l’ancrage voulu. Le changement d’année peut aussi scinder une semaine. L’entrée sans décalage utilise l’ouverture M5 suivante mais porte l’heure du signal (I, `BacktestRunner.jl` 222–250). Distinguer début, disponibilité, décision et exécution.

**Volatilité commune.** Dans I et T, `InputDataProcessing.jl` 11–29 et 31–53, la clôture décalée est alignée sur sa propre ligne, puis la dernière valeur manque. Pour une clôture précédente à 100 et une bougie de 108 à 110 clôturant à 109, le calcul historique donne 2 au lieu de 10 sur une ligne intérieure. La moyenne mobile simple sur 14 observations par défaut modifie les entrées ICT et les classes de risque Ichimoku. Corriger le décalage séparément de tout changement de lissage.

**Ichimoku.** T, `Utility.jl` 28–30 décale de 25 rangs pour un argument de 26. Les lectures M5 et M15 sans pondération utilisent des indices décalés de 5 et 15 lignes. Vérifier les heures de disponibilité en présence de trous. Les sorties pondérées lisent des valeurs M15 au rang courant après jointure au début de la période, avec risque de fuite (T, `InputDataProcessing.jl` 104–145 et `weighted_methods/weighted_exit_method/BacktestRunner.jl` 210, 244, 276). Cette dernière observation concerne une autre variante que l’essai 15.

## Capital, exécution et risque

| Constat | Conséquence pour le rejeu |
|---|---|
| I, `BacktestRunner.jl` 372–378 et `ResultsProcessing.jl` 27–40, 149 additionnent des rendements sur capital variable puis les appliquent à 50 000 USD fixes. | Rapprocher le solde en USD après chaque opération. Deux rendements successifs de +50 % et −50 % donnent −25 % sur le compte. |
| N, `BacktestRunner.jl` 295–306 utilise une base fixe. Les deux moteurs redimensionnent sur le capital brut et retranchent 4,36 USD une fois par transaction dans la mesure nette. | Réserver les coûts avant admission, déduire les frais du solde, distinguer forfait historique et coûts par contrat. Le barème réel reste à établir. |
| T, `PositionManager.jl` 73–118 peut accepter zéro contrat et facturer une clôture. I refuse cette taille. MCL et MGC valent 0,1 USD par tick dans N et 1 dans I (`BacktestRunner.jl` 78–80 et 90–92). | Refuser sans frais toute taille nulle. Vérifier les contrats disponibles à la date, la marge, les changements d’échéance et les valeurs de tick avant simulation. L’écart de valeur ne se traduit pas mécaniquement en rendement multiplié par dix. |
| Les stops sont servis au seuil même en cas de gap. Une entrée différée activée pendant une bougie peut manquer un stop dans cette même bougie. | Tester un gap et la séquence entrée puis stop. L’ordre des extrêmes ne suffit pas à ordonner tous les franchissements. Les deux candidats ICT ont un décalage nul. Voir I et N, `BacktestRunner.jl` 311–357 et 237–289. |
| N, `ResultsProcessing.jl` 454–468 juxtapose les transactions des quatre comptes dimensionnés séparément. | Refaire les admissions sur un compte unique avec engagements simultanés. Les structures historiques I et N, `DataStructures.jl` 41–57, ne conservent pas le contrat retenu, la quantité et la valeur de tick nécessaires à un rapprochement complet. |

**Drawdown et Sharpe.** Dans I et N, `ResultsProcessing.jl` 27–105 et 138–186, seuls les creux suivis d’une récupération sont retenus. La série 100 → 90 → 80 peut afficher 0 % de baisse. Conserver −20 % et une récupération encore ouverte. Inclure le capital de départ et chaque séance, valoriser les positions ouvertes et dater les résultats à leur réalisation. La courbe historique affecte le résultat à la date d’entrée, saute les jours sans entrée et annualise sur 252. Les gains sont classés avant frais. ICT inclut les neutres au dénominateur, Ichimoku les exclut.

## Sélection et contrôles de cohérence

Les trois copies de `Combined_result_analysis.ipynb` ont la même empreinte. Celle d’Ichimoku contient 159 744 lignes dans la sortie de la cellule 2. La cellule 5 filtre sur moins de 114 jours de récupération et un drawdown supérieur à −9 %, puis affiche quatre lignes selon la récupération moyenne. La cellule 6 choisit explicitement quatre identifiants. Les lignes ne constituent pas autant d’expériences indépendantes.

Les quatre tableaux individuels donnent 3 950 + 4 221 + 3 061 + 3 565 = 14 797 transactions. Leurs contributions nettes arrondies totalisent 1 093,11 points. Les frais théoriques de 14 797 × 4,36 = 64 514,92 USD représentent 129,02984 points sur 50 000 USD, cohérents avec 1 222,14 − 1 093,11. Ce rapprochement explique les chiffres publiés sans démontrer la faisabilité du portefeuille.

Les essais ICT ES 25 et NQ 9 sont choisis après comparaison sur des périodes qui se recouvrent. Les données déjà consultées jusqu’en 2025 servent à la recherche. Aucune preuve de validation indépendante des configurations retenues n’a été retrouvée dans les sorties examinées.

La présélection Ichimoku exige un brut supérieur à 100 points, un R² et un Sharpe d’au moins 0,8. Elle réunit cinq lignes par classement sur sept classements, puis dédoublonne les identifiants (N, `ResultsProcessing.jl` 239–259). Les 159 744 lignes sont déjà filtrées sur une récupération maximale inférieure à 700 jours. Le nombre initial d’essais reste inconnu. Pour ICT, les cellules 2 des notebooks ES et NQ filtrent à 66 % de réussite, avec un brut supérieur à 200 et 300 points respectivement. Les cellules 3 sélectionnent ensuite manuellement des identifiants.

## Ordre de validation proposé

1. Figer les paramètres, les chemins d’essai, les unités et les divergences de version. Garder les sorties historiques comme témoins documentaires. Aucun accès aux données futures dans le moteur QuantForge.
2. Sur données synthétiques, modifier les prix du mardi après-midi et tronquer le fichier après la décision du matin. Exiger une décision identique. Couvrir dimanche, changement d’année, trous, gaps, taille nulle, dernière perte et signaux concurrents.
3. Après validation des contrats, comparer les signaux puis les exécutions, les coûts et le compte partagé. Mesurer chaque écart séparément et conserver les refus. Distinguer le scénario historique de 50 000 USD du budget QuantForge de 2 000 EUR.
4. Fixer à l’avance les variantes, les coûts, les témoins et les critères de rejet. Examiner par période et par marché la stabilité du résultat net et les récupérations ouvertes. Garder 2026 intact jusqu’au gel du protocole final.

Les trois revues indépendantes ont porté sur les données, le risque et la sélection. Lecture ciblée avec `rg`, `Get-Content`, `ConvertFrom-Json`, inventaire de fichiers et empreintes. Aucun programme Julia, notebook ou backtest exécuté. Aucun historique minute ni contenu binaire JLD2 analysé.
