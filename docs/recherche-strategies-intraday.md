# Actions américaines en intrajournalier — protocole de recherche

Version du 27 décembre 2026. Aucune simulation réalisée à ce stade. Les seuils proposés ci-dessous sont des hypothèses à enregistrer avant les essais. Aucun ordre réel.

## Question principale

À capital et risque plafonnés, la cassure du plus haut des cinq premières minutes sur des actions à fort volume relatif apporte-t-elle un gain journalier net supérieur à celui de deux règles plus simples ?

### Expérience A — cassure à l'ouverture

1. Utiliser les heures de New York et le calendrier de la place, séances écourtées comprises. Retenir les actions ordinaires américaines cotées à la date étudiée, y compris les titres radiés depuis. Exclure les ETF. Travailler en séance régulière. Traiter les divisions d'actions de manière cohérente sur les prix et les volumes.
2. À 9 h 35, exiger un cours d'ouverture supérieur à 5 $, un volume quotidien moyen sur 14 séances d'au moins un million de titres et un ATR quotidien à 14 périodes supérieur à 0,50 $. Calculer ces deux indicateurs sur les séances terminées la veille. Utiliser le lissage de Wilder pour l'ATR. Exclure et dénombrer les historiques incomplets.
3. Calculer le volume relatif (RVOL) en divisant le volume de 9 h 30 incluse à 9 h 35 exclue par sa moyenne sur le même intervalle des 14 séances précédentes. Exiger un dénominateur positif et la même convention de traitement des enchères chaque jour.
4. Garder les bougies haussières de cinq minutes avec RVOL ≥ 1. Classer par RVOL décroissant, puis par identifiant stable. Retenir au plus trois candidats. Figer la liste. Une tentative par titre et par jour.
5. Après réception de la bougie complète, surveiller le franchissement du plus haut augmenté d'un échelon de cotation. Simuler l'achat au premier prix exécutable après déclenchement. Annuler les entrées restantes à 10 h 30. Aucune exécution rétroactive au plus haut si le marché a sauté ce niveau.
6. Après achat, placer le seuil de protection à 0,10 × ATR sous le prix exécuté. Sortir au déclenchement ou lancer la liquidation cinq minutes avant la clôture, selon le premier événement. Contrôler les positions restantes et signaler toute impossibilité de sortir, notamment en cas de suspension.

Les [travaux de Zarattini, Barbon et Aziz, sections 3 et 4](https://concretumgroup.com/wp-content/uploads/2026/02/A-Profitable-Day-Trading-Strategy-For-The-U.S.-Equity-Market.pdf) motivent le signal. L'achat seul, la sélection réduite, les limites horaires et le dimensionnement sont des adaptations du projet. Le [prototype C# de QuantConnect](https://www.quantconnect.com/research/18444/opening-range-breakout-for-stocks-in-play/p1) illustre la sélection et les ordres. Son univers diffère et son test publié se limite à 2016.

### Témoins pour isoler les effets

| Portefeuille simulé séparément | Règle modifiée | Question |
|---|---|---|
| T1 | Parmi les bougies haussières admissibles avant filtrage RVOL, tirer autant de candidats que dans A, sans utiliser le RVOL individuel. Moyenne sur 100 tirages reproductibles, graines 1 à 100. | Le volume aide-t-il à choisir les titres ? |
| T2 | Même liste que A, achat dès le premier prix exécutable après le calcul de 9 h 35. | Attendre la cassure apporte-t-il quelque chose ? |

Conserver pour chaque portefeuille les mêmes plafonds, frais, règles de protection et de clôture. Comparer les résultats journaliers appariés, y compris les jours sans opération. Publier aussi le montant engagé et le temps d'exposition. Les 100 tirages ne multiplient pas le nombre de séances observées.

## Deuxième expérience — rebond après une ouverture en baisse

Tester séparément sur le même univers liquide. À 9 h 35, sélectionner les actions dont le prix d'ouverture se situe au moins un ATR sous la clôture précédente, après correction des opérations sur titres et exclusion des détachements de dividende. Exiger une première bougie haussière clôturant encore sous la clôture précédente. Classer les trois plus grands écarts en unités d'ATR. Acheter au franchissement du plus haut comme dans A, uniquement si le prix reste inférieur à la clôture précédente. Annuler à 10 h 30.

Sortir au premier des trois événements suivants — retour à la clôture précédente, stop sous le plus bas des cinq premières minutes d'un échelon, 11 h 30. Tester ensuite l'apport de cette règle au portefeuille A avec partage du cash, une seule entrée par titre et priorité à A en cas de doublon. Mesurer les pertes communes, les signaux évincés et la baisse maximale du portefeuille combiné.

Cette adaptation exploratoire diffère du [travail de Stübinger et Schneider sur les écarts nocturnes](https://www.mdpi.com/1911-8074/12/2/51), fondé sur un test de saut et une couverture indicielle sur 1998–2015. Ses performances ne s'appliquent pas à notre variante.

## Contraintes communes aux simulations

- Capital de départ de 2 000 € converti en USD au taux observable au départ. Suivre séparément change, performance de trading en dollars et valeur du compte en euros. Actions entières, sans levier. Réserver les liquidités et le risque des ordres en attente. En [compte espèces IBKR](https://www.interactivebrokers.ie/support/faq/content/buying-power-less-than-available-699740704), réintégrer les ventes au règlement à J+1 ouvré.
- Plafond initial de 500 $ par achat, frais à provisionner en plus. Choisir la plus grande quantité entière respectant à la fois le budget, le cash réglé disponible et le risque prévu. Risque estimé = quantité × distance au stop + coûts aller-retour. S'abstenir si une seule action dépasse un plafond. Un saut de prix peut dépasser la perte prévue.
- Limites expérimentales de 5 € de risque par opération et 10 € cumulés simultanément. Suspendre les entrées à 20 € de pertes sur la journée ou 40 € sur la semaine, réalisées et latentes. À 5 % sous le plus haut du compte, suspendre et examiner. Montrer la date du premier arrêt et poursuivre séparément une simulation d'observation sans reprise automatique.
- Appliquer le [barème IBKR Tiered États-Unis](https://www.interactivebrokers.ie/en/pricing/commissions-stocks.php) avec minimum par ordre, plafond et frais externes. Vérifier les conditions du compte et du routage. Adapter le [modèle de commissions LEAN](https://github.com/QuantConnect/Lean/blob/master/Common/Orders/Fees/InteractiveBrokersFeeModel.cs) et le [glissement par défaut](https://www.quantconnect.com/docs/v2/writing-algorithms/reality-modeling/brokerages/supported-models/interactive-brokers).
- Avec des bougies seules, simuler 4, 10 et 20 points de base aller-retour de fourchette et glissement cumulés en plus des frais. Ce sont des scénarios. Avec des cotations, acheter à l'offre et vendre à la demande en tenant compte du délai, sans compter la fourchette deux fois. Si une minute contient entrée et stop possibles, simuler le cas défavorable et compter les ambiguïtés. Rejouer les cas décisifs à résolution plus fine avant toute conclusion.

## Décision avant toute exécution réelle

1. Développer sur 2022–2023. Vérifier les horodatages, les frais, le règlement, les ordres simultanés et les sorties lors de séances écourtées. Vérifier notamment que cinq actions à 100 $ coûtent 0,70 $ de commissions minimales aller-retour en deux ordres, plus 0,20 $ avec le scénario de 4 points de base, avant frais externes.
2. Valider sur 2024–2025. Enregistrer les règles, les variantes essayées, la version de LEAN et la source de données. Réserver les séances terminées de 2026 à une évaluation finale unique. Toute modification inspirée de ces résultats demandera de nouvelles données pour la confirmer.
3. Rapporter le gain moyen net par séance et par opération, le pire jour, la baisse maximale, le nombre de jours actifs, le poids des cinq meilleurs jours et les coûts. Inclure des scénarios à 0, 50 et 100 € par mois de services fixes, hors fiscalité. Pour chaque comparaison, estimer un intervalle à 95 % par rééchantillonnage des mêmes blocs de cinq séances consécutives pour tous les portefeuilles.
4. Écarter une règle déficitaire après coûts sur la période finale. Préférer le témoin plus simple si la complexité supplémentaire n'apporte rien. Si le signe du gain est incertain ou dépend des hypothèses d'exécution, classer le résultat comme non concluant. Ne jamais présenter le meilleur scénario comme le rendement attendu.
5. Pour passer en simulation connectée, exiger un gain net positif avec les coûts fixes envisagés, robuste au scénario de 10 points de base, et un risque compatible avec les limites. Y vérifier les prix exécutables, délais, rejets, redémarrages et rapprochements avec le courtier. Une simulation favorable ne suffit pas à autoriser des ordres réels.

### Extension éventuelle aux annonces de résultats

Une fois A mesurée, comparer A seule, A filtrée sur l'existence d'une annonce connue à 9 h 35, puis A filtrée par classification du texte initial de cette annonce. Archiver les heures de publication et de réception. Pour éviter la mémorisation de faits ultérieurs par un modèle récent, confirmer tout avantage en observation prospective. Déduire le coût des données, des inférences et des occasions manquées. Les [travaux sur la réaction immédiate aux résultats hors séance](https://arxiv.org/abs/2601.08962) portent sur un autre horizon et ne valident pas ce filtre.
