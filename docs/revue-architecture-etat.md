# Revue d'architecture — état actuel

## Portée

Revue indépendante du code présent dans l'arbre de travail, y compris les modifications non commitées. Elle évalue la lisibilité et la préparation aux travaux futurs ; elle ne valide ni les résultats historiques ni une exploitation réelle. Les données, rapports et protocoles figés sont conservés.

La structure générale est adaptée à la recherche locale : Core ne dépend ni de LEAN ni d'un fournisseur ; Backtesting et Infrastructure dépendent du cœur, et LEAN reste hors de la solution principale. Les tests existants couvrent notamment risques, contrats, calendrier, ambiguïtés et stratégies. La croissance des variantes nécessite cependant une orchestration plus claire avant l'ajout d'autres marchés ou d'un flux prospectif.

## Constats prioritaires

1. **Risque financier — portée du modèle.** [FuturesAccount](../src/QuantForge.Backtesting/FuturesAccount.cs) réserve une marge initiale supposée, sans appel de marge, marge de maintenance ou liquidation de courtier. [IchimokuReplay](../src/QuantForge.Backtesting/IchimokuReplay.cs) utilise un budget de risque fixe en USD, une valorisation à la clôture des minutes et une date de risque déduite de la liquidation UTC, non d'une date de transaction CME vérifiée. Ces limites sont connues et doivent rester visibles dans les scénarios ; un résultat de petit compte ne prouve pas sa faisabilité réelle.
2. **Intégrité des preuves — frontière de l'API.** `IchimokuReplayMinute.ResolvedInterruption` est un booléen et `allowResolvedInterruptions` active son traitement ; la console actuelle vérifie les preuves de statut et de provenance, mais un appel direct peut fournir le booléen sans preuve. Pour une réutilisation future, envisager une façade d'orchestration qui valide et transporte une preuve typée, sans faire dépendre Core de Databento. Ne pas supprimer le garde existant avant tests d'intégration et de parité.
3. **Console — complexité et tests.** [Program.cs](../src/QuantForge.Console/Program.cs) répète les ensembles de modes et les positions d'arguments ; une variante ajoutée peut être oubliée dans une branche. Aucune invocation automatisée de la console n'a été identifiée dans les tests existants. Avant extraction, ajouter des tests de bout en bout pour modes strict, provenance, interruptions et erreurs, puis séparer les commandes progressivement en conservant leurs interfaces et les témoins.
4. **Chronologie et volume.** [EsReplayCalendar](../src/QuantForge.Infrastructure/MarketData/EsReplayCalendar.cs) et [EsObservedCalendar](../src/QuantForge.Infrastructure/MarketData/EsObservedCalendar.cs) préchargent une séance avant d'émettre sa première minute. Cela ne démontre pas une fuite dans les signaux, mais ne convient pas tel quel à un flux prospectif. [EsOhlcvProvenance](../src/QuantForge.Infrastructure/MarketData/EsOhlcvProvenance.cs) matérialise le rejeu et les partitions en mémoire ; mesurer le pic d'utilisation avant de généraliser, puis privilégier une lecture bornée et vérifiable si nécessaire.
5. **Maintenance des variantes et reproductibilité.** Les validateurs strict et à heures d'événement égales répètent des contrôles temporels, avec risque de correction appliquée à un seul. Toute factorisation exige des tests de parité et le maintien de leurs conventions distinctes. Les sorties de console ne produisent pas systématiquement le manifeste complet liant code, binaires, configuration, calendrier, roulement et statuts ; automatiser ce manifeste avant une expérience reproductible généralisée.

## Documentation et nettoyage

Le journal [sprint-01.md](sprint-01.md) est une chronologie, pas une liste de tâches actuelle ; son introduction et la fiche de préparation historique l'indiquent désormais. Le README distingue les commandes et leurs limites. Les anciennes phrases décrivant l'absence de fonctionnalités ont été replacées dans leur époque sans modifier les protocoles figés.

Aucune suppression de code, configuration ou document n'est démontrée sûre à ce stade. Le calendrier exploratoire et ses commandes servent encore au témoin ; les variantes et outils LEAN/Short/Hours ont des usages ou conservent des décisions. Un contrôle mécanique de 52 Markdown n'a relevé aucun lien relatif manquant ; il ne vérifie ni les liens externes ni les fragments et ne prouve pas qu'un fichier est utilisé. Conserver les données locales, rapports, manifestes, notebooks et protocoles historiques.

## Ordre suggéré

1. Tests automatisés des commandes existantes et production d'un manifeste d'expérience complet.
2. Séparer progressivement la console et les preuves de l'orchestration, sans changer les résultats de référence.
3. Décider ensuite des besoins d'un flux prospectif et mesurer les coûts mémoire ; n'ajouter la marge de maintenance et les calendriers de risque que dans un modèle spécifié et testé.
4. Réexaminer les suppressions après inventaire des points d'entrée et des références historiques ; éviter de supprimer les témoins pour réduire la taille apparente du dépôt.
