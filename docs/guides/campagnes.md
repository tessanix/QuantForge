# Campagnes de recherche

Une campagne regroupe les résultats d'un plan d'essais ou d'un dossier de rapports locaux. Pour les nouvelles études, versionner le protocole, le plan reproductible ou son générateur et les décisions qui changent le projet. Les sorties automatiques restent dans `results/campaigns/`, hors Git. Aucun bilan Markdown individuel à produire pour chaque réglage.

Le [catalogue](commandes.md) regroupe la syntaxe des commandes et les outils hors solution. Pour compter sans simuler, utiliser uniquement la forme `explore <plan> --count`. Une destination commençant par deux tirets est refusée avant la lecture du plan.

## Grilles paramétriques

Le format `qf.parameter-grid.v1` associe une définition existante à des listes, des intervalles numériques ou des profils de risque. Les chemins partent de la racine du dépôt. Le [plan de démonstration](../../configs/examples/orb/grid-parameters-demo.json) reprend les neuf essais ORB synthétiques. Pour compter sans simuler, puis exécuter dans un dossier libre, utiliser

```powershell
dotnet run --no-build --project src/QuantForge.Console -- explore configs/examples/orb/grid-parameters-demo.json --count
dotnet run --no-build --project src/QuantForge.Console -- explore configs/examples/orb/grid-parameters-demo.json results/campaigns/param-demo-01 --detail Summary --workers 2
```

Le comptage fonctionne aussi sur les grilles propres à chaque stratégie. Il contrôle la structure du plan, les axes et le niveau de détail. Il ne vérifie ni les données de marché, ni les fichiers des profils, ni la capacité mémoire ou disque. L’exécution effectue ses contrôles habituels.

### Exemple avec une exclusion

```json
{
  "version": "qf.parameter-grid.v1",
  "definition": "configs/examples/orb/experiment-orb-demo.json",
  "parameters": {
    "triggerTicks": [1, 2, 3],
    "minimumRelativeVolume": { "start": 1, "stop": 1.5, "step": 0.25 }
  },
  "exclude": [{ "triggerTicks": 2, "minimumRelativeVolume": 1.25 }],
  "detail": "Summary"
}
```

Ce plan retient huit essais et écarte explicitement un couple. Une exclusion doit désigner exactement une combinaison complète des axes fournis. Le programme refuse les doublons, les valeurs absentes, les exclusions partielles ou répétées et les plans entièrement exclus. Une valeur invalide fait échouer le plan, même si une exclusion la mentionne.

### Axes disponibles dans leur ordre de parcours

| Stratégie | Axes dans l’ordre du plan | Contraintes |
|---|---|---|
| ORB synthétique, mode Backtest | `triggerTicks`, `minimumRelativeVolume`, `stopAtrFraction`, `maxCandidates`, `riskPerTradeEur`, `maxOpenRiskEur`, `slippageBps`, `stopFill`, `exitMode`, `drawdownLimitEnabled` | Les deux premiers axes sont obligatoires. Ticks et nombre de candidats entiers strictement positifs. Volume relatif, fraction d’ATR et montants en euros strictement positifs. Glissement en points de base entre 0 inclus et 10 000 exclus. |
| ICT, mode Replay | `minimumAtrPoints`, `wickDistanceAtr`, `oppositeWickAtr`, `riskProfile`, `exitSlippageTicks`, `drawdownLimitEnabled` | Seuil ATR en points positif ou nul, distances en multiples d’ATR strictement positives. Valeurs par défaut de 0,5, 2 et 3. Objectifs fixes de 1R et 3R. |
| Ichimoku | `riskBudgetUsd`, `exitSlippageTicks`, `riskProfile`, `drawdownLimitEnabled` | Budget isolé en USD positif ou nul. Le verrou exige un moniteur de risque préexistant ou un profil explicite. |

Le glissement de sortie des futures se mesure en ticks entiers positifs ou nuls. Le verrou accepte uniquement des booléens JSON. Le désactiver conserve les autres plafonds. Au moins un axe est requis. Pour ICT et Ichimoku, le format utilise une définition, un bloc et un profil de départ. Conserver les plans spécialisés pour croiser plusieurs blocs ou plusieurs fichiers de configuration. Les coûts, marges et calendriers non exposés restent ceux du scénario initial.

### Choix et contraintes

La [grille ORB avec contraintes](../../configs/examples/orb/grid-constraints-demo.json) donne 64 combinaisons brutes. Le risque par transaction ne peut dépasser le plafond de risque ouvert. Le moteur écarte 16 combinaisons et conserve les 48 autres. Fournir les deux axes de risque ensemble, ou les omettre pour garder les deux valeurs de départ.

- `stopFill` accepte `MinuteLow` et `StopPrice`.
- `exitMode` accepte `Close`, `Time60`, `Trailing` et `Target2R`. La variante `NearStopTarget1R` exige des plus bas par minute absents du CSV synthétique.
- Une comparaison facultative au niveau du plan filtre deux axes compatibles. ORB admet `riskPerTradeEur` à gauche et `maxOpenRiskEur` à droite, avec `<=` par défaut ou `<`. ICT admet `wickDistanceAtr` à gauche et `oppositeWickAtr` à droite, avec `<`, `<=`, `>` ou `>=`. Sans contrainte explicite, ICT conserve toutes les paires.
- Le champ `excluded` du comptage additionne les refus par comparaison et les exclusions explicites. Une exclusion déjà écartée par comparaison est une erreur. Les listes non triées gardent leur ordre. Sur un grand axe de droite, un ordre croissant accélère l’accès par rang.

### Profils de risque pour ICT et Ichimoku

Exemple de fragment de plan ICT. Ces chiffres illustrent le format sur un compte fictif. Ils ne constituent pas une recommandation de risque.

```json
{
  "parameters": {
    "wickDistanceAtr": [1, 2],
    "oppositeWickAtr": [2, 3],
    "riskProfile": [
      { "id": "A", "riskBudgetUsd": 22, "dailyLossUsd": 44, "weeklyLossUsd": 88, "drawdownFraction": 0.05 },
      { "id": "B", "riskBudgetUsd": 55, "dailyLossUsd": 110, "weeklyLossUsd": 220, "drawdownFraction": 0.05 }
    ],
    "drawdownLimitEnabled": [true, false]
  },
  "constraint": { "left": "wickDistanceAtr", "operator": "<", "right": "oppositeWickAtr" }
}
```

Trois paires de distances, deux profils et deux états du verrou donnent douze essais. Chaque profil lie le budget et les plafonds journalier et hebdomadaire en USD, tous strictement positifs, à une fraction de drawdown dans ]0, 1]. Les identifiants doivent être distincts sans tenir compte de la casse. Les doublons économiques sont refusés. Fournir le verrou explicitement avec cet axe et ne pas ajouter de budget indépendant. Une exclusion désigne un profil par son identifiant exact, par exemple `"riskProfile": "A"`. Le rapport conserve les valeurs effectives. Les seuils ne garantissent pas la perte maximale.

### Ordre et reprise

Les listes gardent leur ordre. Le dernier axe indiqué dans le tableau varie le plus vite, indépendamment de l’ordre des clés JSON. Un intervalle part de `start` et avance par pas décimal strictement positif. La borne `stop` est incluse si le pas l’atteint exactement. Les valeurs d’un même axe doivent être distinctes, y compris après normalisation de 1 et 1.00.

Les axes sont stockés en mémoire. Le moteur calcule chaque combinaison à partir de son rang, sans construire la liste du produit cartésien. Les limites du nouveau format sont un million de valeurs par axe et 2 147 483 647 essais retenus. Ce sont des limites du format, sans garantie de débit. Les numéros de rejeu commencent à 1 après exclusions. Les identifiants des variantes ICT et Ichimoku utilisent le rang avant exclusions. Le numéro de rejeu reste celui du catalogue.

Pour les grandes grilles, privilégier `Summary`, vérifier le nombre d’essais puis utiliser les [options de reprise](#parallélisme-et-reprise). Conserver le plan, sa définition, les données, le code et les binaires de la campagne pour un rejeu strict.

## Définition commune

Le fichier [experiment-orb-demo.json](../../configs/examples/orb/experiment-orb-demo.json) est utilisable seul, dans un plan JSONL ou comme base d’une grille. Toutes les références sont résolues depuis la racine du dépôt, y compris les chemins à l’intérieur des fichiers. Les destinations doivent être nouvelles.

```powershell
dotnet run --no-build --project src/QuantForge.Console -- experiment-run configs/examples/orb/experiment-orb-demo.json
dotnet run --no-build --project src/QuantForge.Console -- campaign-run configs/examples/orb/campaign-definition-demo.jsonl results/campaigns/base-01
dotnet run --no-build --project src/QuantForge.Console -- explore configs/examples/orb/grid-definition-demo.json results/campaigns/axes-01 --workers 2
```

En C#, `ExperimentDefinition.Load(path)` lit et contrôle la structure. `ExperimentRunner.RunDefinition(path)` vérifie les fichiers et retourne le rapport natif et son manifeste. En console, ajouter `--manifest <nouveau.json>` pour enregistrer le manifeste. Le protocole est déjà dans la définition. Les justificatifs incluent son empreinte et celle de la définition. Un changement de la définition, même un espace, interdit le rejeu strict de la grille initiale.

Pour une grille, `explore` déduit la stratégie de la version du plan ou, pour une grille liée, du champ `strategy` de la définition. L’appel C# correspondant est `ExplorationRunner.RunAsync(path, destination, options)`. Les champs `command` des formats v1 sont des identifiants persistés. Ils restent nécessaires à la lecture des justificatifs.

### Champs de qf.definition.v1

Les sept champs sont obligatoires. Utiliser `version` égal à `qf.definition.v1`, `strategy`, `mode`, `stage` (`Synthetic` ou `Historical`), `protocol` (chemin du protocole), `config` (fichier des réglages) et `inputs` (objet de chaînes nommé selon le tableau). La casse est significative. Les champs supplémentaires, doublons et valeurs vides sont refusés. La nature déclarée reste sous la responsabilité de l’auteur. Une étude historique reste exploratoire.

| Stratégie | Mode | Champs exacts dans `inputs` |
|---|---|---|
| ORB | Session, uniquement synthétique | scenario |
| ORB | Backtest | options, data |
| ORB | Replay2023, Study2023 | options, universe, directory |
| ORB | Compare2023 | options, universe, directory, plans |
| ICT | Replay | data, sessions, partitionManifest, statusManifest, statusDirectory, contract |
| Ichimoku | Replay, Observed | data |
| Ichimoku | Calendar, CalendarV1 | data, sessions, rolls |
| Ichimoku | Diagnostic | champs de Calendar et statusDirectory, statusManifest, coverageAssumption |
| Ichimoku | Provenance, Resolved, EqualEvents | champs de Diagnostic et normalizedDirectory, rawDirectory |

ICT impose une échéance explicite dans `contract`. Ichimoku conserve l’hypothèse explicite `AssumedCompleteSourceNoTrades` dans les modes avec `coverageAssumption`. Les fichiers de configuration et les règles financières restent ceux des moteurs existants.

### Références dans les plans

Chaque ligne non vide du [plan JSONL](../../configs/examples/orb/campaign-definition-demo.jsonl) doit fournir un identifiant et un chemin de définition. Exemple en UTF-8

`{"id":"orb-base","definition":"configs/examples/orb/experiment-orb-demo.json","keepTrace":true}`

Le champ `keepTrace` est facultatif et vaut faux par défaut. La définition porte la nature des données, le protocole et les entrées nommées. Les tableaux positionnels `arguments` sont refusés. Une ligne invalide est enregistrée en échec et le traitement continue. Le code de sortie est alors 1.

Une grille liée utilise `version` égal à `qf.definition-grid.v1`, `definition` et les axes ci-dessous. Les options communes `detail` et `includeSessions` restent facultatives. Les paramètres de parallélisme restent séparés de la définition.

- ORB accepte un Backtest synthétique avec `triggerTicks` et `minimumRelativeVolume`. Ces deux axes remplacent les valeurs correspondantes du profil pour chaque combinaison. Voir [l’exemple](../../configs/examples/orb/grid-definition-demo.json).
- ICT commence par le bloc de la définition, identifié par son échéance, avec le profil `base`. Les listes `additionalBlocks`, `additionalProfiles` et `entries` sont facultatives. Chaque bloc supplémentaire fournit `id`, `contract`, `data`, `sessions`, `partitionManifest`, `statusManifest` et `statusDirectory`, comme dans [le plan multibloc existant](../../configs/ict/parameterGrids/ict-grid-long.json). Les blocs suivent l’ordre déclaré. Tous utilisent le même protocole et la même nature de données. Le moteur croise les blocs, profils et variantes d’entrée. Chaque essai démarre avec un compte indépendant. Les identifiants en double et les blocs de données répétés sont refusés avant publication.
- Ichimoku reprend les données et le mode de la définition avec le profil `base`. Ajouter éventuellement `additionalProfiles`. Comme pour ICT, chaque profil supplémentaire a les champs `id` et `settings`. Les doublons sont refusés.

## Utilisation

### Justificatifs d’une expérience individuelle

Pour enregistrer les justificatifs, ajouter `--manifest <nouveau-fichier.json>` à `experiment-run`. Le protocole est obligatoire dans la définition. Le manifeste identifie les fichiers, les sources locales, les binaires et les octets de sortie. Il refuse tout écrasement. Ces empreintes ne prouvent ni l’authenticité des données ni la correspondance des sources et des binaires.

Exécuter les expériences depuis la racine du dépôt. L'identité recense sous `src/` les fichiers `.cs`, `.csproj`, `.props`, `.targets` et `.resx`, ainsi que les fichiers de construction racine reconnus ; elle ne recense pas les tests, scripts ou autres documents. Les chemins absolus figurent dans le manifeste : le conserver localement et éviter d'y référencer des secrets. Les contrôles avant et après calcul ne garantissent pas l'absence d'une modification transitoire.

L'empreinte du rapport correspond aux octets UTF-8 émis sur la sortie standard. Une redirection PowerShell peut les transcoder ou ajouter une marque UTF-8 : comparer alors les octets capturés directement plutôt que supposer que le fichier redirigé est identique.

### Séance synthétique et dimensionnement

Les montants sont en decimal. Le taux usdPerEur indique le nombre de dollars par euro. Le cash disponible exclut les réservations. Le risque engagé inclut les ordres en attente. Le calcul réserve les coûts aller-retour en totalité et arrondit la quantité à l'entier inférieur sous les trois plafonds de montant, de cash et de risque. Les coûts sont hypothétiques et combinent un montant fixe et des points de base du nominal. Le scénario doit préciser tickSizeUsd. Le stop vendeur est arrondi vers le bas avant dimensionnement. Le modèle ne simule ni tarification complète ni saut de prix. Le stop ne garantit aucune perte maximale.

Le JSON renvoyé contient les événements UTC, les transactions closes et le rapprochement du compte en USD. Le scénario du 10 mars 2026 utilise 2 200 USD, équivalent fictif de 2 000 EUR au taux de 1,10. Résultat de contrôle : deux opérations, +5,70 USD net et risque final nul. Aucun rendement ne peut en être déduit.

Le scénario fournit une bougie initiale par symbole et des statistiques historiques précalculées. rangeMinutes et historySessions doivent coïncider avec la configuration. Les bougies retardées sont exclues au classement, les égalités départagées par symbole. Une tentative par titre, au premier prix observé au moins un pas au-dessus du haut. Les prix après ouverture sont ordonnés par secondsFromOpen puis par ordre du fichier. La fenêtre de 55 minutes exclut sa borne finale. La liquidation requiert un prix dans les cinq dernières minutes avant la clôture. Sans prix le scénario échoue.

Ce rejeu local sur événements synthétiques suppose une exécution intégrale au prix observé avec coûts aller-retour réservés à l’entrée. Les produits des ventes restent indisponibles. Le calendrier hors week-end, les jours fériés et les séances écourtées sont à renseigner dans les scénarios. Aucun flux réel, courtier ou moteur LEAN ne participe à ce test.

### Verrou de drawdown

Les simulations ORB et le rejeu futures Ichimoku acceptent `drawdownLimitEnabled` dans leurs options de risque : `true` par défaut, `false` pour désactiver uniquement le verrou persistant de drawdown. Les plafonds journaliers et hebdomadaires, les contraintes de position et les sorties de protection restent actifs ; un seuil `drawdownFraction` valide reste requis. Pour ORB, utiliser l’axe `drawdownLimitEnabled` de la [grille avec contraintes](../../configs/examples/orb/grid-constraints-demo.json) avec les valeurs `[true, false]`. Comparer à configuration et données identiques, en conservant rapport et manifeste. Un tel scénario peut subir des pertes et un drawdown plus importants.

Pour Ichimoku et ICT, le verrou se trouve dans `riskLimits`. Sur Ichimoku, `riskLimits: null` désactive aussi les limites journalière et hebdomadaire.

Depuis la racine après compilation, choisir à chaque fois une destination libre. Ce plan lance une simulation ORB sur données fictives. Ouvrir `index.html` dans le dossier créé.

```powershell
dotnet run --no-build --project src/QuantForge.Console -- campaign-run configs/examples/orb/campaign-definition-demo.jsonl results/campaigns/essai-01
dotnet run --no-build --project src/QuantForge.Console -- campaign-read results/campaigns/essai-01 ORB
dotnet run --no-build --project src/QuantForge.Console -- campaign-detail results/campaigns/essai-01 1
```

Utiliser des plans locaux de confiance, sans secret. Les téléchargements, commandes arbitraires et campagnes imbriquées sont exclus.

### Regrouper les variantes économiques

Dans les nouvelles grilles, `economicId` apparaît sur la ligne de mesures et dans `parameters.trial.economicId`. Le préfixe `qf.economic.v1:` identifie le schéma. Ce regroupement compare les valeurs effectivement appliquées à même nature de données, préparation, fenêtre, moteur, réglages, coûts, risque et graine. Sur ORB, un axe fixé à son défaut retrouve la même identité que le défaut implicite. Sur ICT et Ichimoku, la clé réutilise l’empreinte d’évaluation des paramètres effectifs. Les chemins et la place dans le plan ne constituent pas une différence économique.

Conserver le plan, son protocole et toutes les tentatives. Compter séparément les variantes, les essais et les répétitions. Une clé absente dans une ancienne campagne indique une équivalence inconnue. Les champs historiques `evaluationId` et `configSha256` peuvent encore dépendre de la représentation des axes ORB. Ne pas les utiliser seuls pour dédupliquer entre plans. Une égalité d’identité économique ne démontre ni indépendance statistique ni rentabilité.

### Niveaux de détail et rejeu

Les plans de grille acceptent un champ JSON `detail`. L'option finale `--detail <niveau>` prime sur la valeur du plan. En l'absence de choix, le niveau est `Summary`. Pour compatibilité, `includeTrace: true` sélectionne `Full` et `includeTrace: false` sélectionne `Summary`. Un plan contenant les deux champs est refusé. Les séries par séance restent une option indépendante, désactivée par défaut. Pour minimiser le volume, omettre `includeSessions` ou choisir `false`.

| Niveau | Contenu des justificatifs | Usage |
| --- | --- | --- |
| `Summary` | Paramètres, identités, mesures, état, motif d'arrêt et exposition si connue. Les champs `trace` et `transactions` restent nuls. | Exploration de la grille |
| `Trades` | Même contenu et liste ordonnée `transactions`, vide en l'absence de clôture. | Étude des opérations |
| `Full` | Même socle et rapport natif complet dans `trace` en base64, avec les transactions sous leur forme native. | Contrôle détaillé du moteur |

Une transaction comporte l'instrument, le sens, la quantité, les heures UTC, la séance, les prix exécutés, le net, les frais et le motif de sortie lorsqu'ils sont connus. Les prix sont exprimés en USD par action ou en points d'indice. Le net en USD comprend les frais et le glissement appliqués. La fin d'un préfixe en position ne produit aucune transaction fictive. Les exécutions refusées et les ordres expirés sont à examiner dans la trace native. Les justificatifs restent dans le flux compressé. La page HTML affiche les mesures, le niveau et le rang d'origine vérifié dans le détail d'une ligne.

```powershell
dotnet run -c Release --no-build --project src/QuantForge.Console -- explore configs/examples/orb/orb-grid-demo.json results/campaigns/operations-01 --detail Trades
dotnet run -c Release --no-build --project src/QuantForge.Console -- campaign-detail results/campaigns/operations-01 4
dotnet run -c Release --no-build --project src/QuantForge.Console -- campaign-replay results/campaigns/operations-01 4 results/campaigns/audit-04
```

Le numéro désigne le `job` local, à partir de 1. La commande accepte un essai complet d'une grille produite avec les mêmes versions. Utiliser uniquement des campagnes locales de confiance. La relecture des flux compressés reste séquentielle. Le plan original doit rester accessible au chemin enregistré. Le moteur vérifie ses entrées, y compris le protocole, le code et les binaires. Il prépare le bloc concerné et simule uniquement l'ordinal sélectionné. Les contrôles préalables communs restent actifs. Un nouveau lot d'un essai conserve la clé scientifique originale. La nouvelle ligne porte le numéro local 1.

Avant publication, le rejeu compare les paramètres, la fenêtre, les mesures et les séries éventuellement demandées. Si une trace originale existe, son empreinte doit aussi concorder. Toute divergence empêche la publication du nouveau dossier. Le justificatif `replay` conserve le numéro original, l'empreinte du manifeste initial et les contrôles réalisés. L'identité des métriques seule ne démontre pas l'identité de chaque décision lorsque la première simulation était compacte.

### Profiler les niveaux sur données synthétiques

Depuis la racine, le [programme de mesure](../../tools/benchmarks/MeasureExploration.cs) crée les plans locaux de 100 puis 1 000 variantes et exécute six processus distincts sur les observations ORB fictives. Chaque campagne utilise dix seuils de déclenchement de 1 à 10 ticks et 10 ou 100 seuils de volume relatif à partir de 0,75, avec un pas de 0,1 ou 0,01. Les séries sont désactivées. Les mesures et paramètres sont rapprochés entre niveaux. Les transactions sont contrôlées sur la trace native, y compris leurs prix, leurs horaires et leurs frais.

```powershell
dotnet build QuantForge.slnx -m:1 -c Release
dotnet run --file tools/benchmarks/MeasureExploration.cs --artifacts-path .cli/measure-exploration -- results/exploration-essai-01
```

Le fichier `measurements.json` donne les durées internes en millisecondes, la taille du dossier publié en octets, les allocations managées cumulées pendant la commande et le pic de mémoire résidente du processus. Les durées incluent les premiers appels du moteur et la publication. La lecture des mesures et les vérifications supplémentaires sont chronométrées séparément ou exclues. Le cache du système peut évoluer. Répéter avant de dimensionner les travailleurs et mesurer les familles sur leurs propres volumes. Aucun débit de trading réel ne s'en déduit.

### Parallélisme et reprise

Les trois grilles acceptent les mêmes options. Chaque compte avance dans l'ordre des observations. Seuls des essais indépendants d'un bloc compatible sont distribués. Le coordinateur restitue les résultats dans l'ordre du plan par groupes de 64 au plus. Les paramètres de calcul, les seuils de risque et les frais restent inchangés.

| Option | Effet |
| --- | --- |
| `--workers N` | Maximum demandé, 1 par défaut. Le nombre admis dépend du nombre de processeurs logiques accessibles, des essais du lot et du budget. |
| `--memory-mib N` | Budget indicatif d'admission, 1 024 Mio par défaut. Refus si la réserve nécessaire à un seul essai est indisponible. |
| `--buffer-mib N` | Réserve incluse dans le budget, 16 Mio par défaut. Les paramètres avec séries, transactions et traces dépassant la part d'un travailleur sont écrits dans un fichier temporaire privé et vérifiés par SHA-256 à la relecture. |
| `--progress` | Progression sur la sortie d'erreur, essais vérifiés, nombre repris, débit et durée restante approximative. |
| `--checkpoint dossier` | Créer ou reprendre un journal local, dans un répertoire disjoint de la campagne finale. Sans cette option, seule la campagne finale est publiée. |
| `--pause-after N` | Avec journal, arrêter après N nouveaux lots ou à épuisement du plan, sans publier la campagne globale. Code de sortie 3, comme pour une annulation contrôlée. |

Pour essayer la reprise sur la petite grille synthétique, depuis la racine après compilation Release, choisir des chemins libres. Les neuf essais tiennent dans un lot. La seconde commande vérifie ce lot et publie la campagne.

```powershell
dotnet run -c Release --no-build --project src/QuantForge.Console -- explore configs/examples/orb/orb-grid-demo.json results/campaigns/orb-reprise-01 --detail Summary --workers 4 --checkpoint results/journals/orb-01 --pause-after 1 --progress
dotnet run -c Release --no-build --project src/QuantForge.Console -- explore configs/examples/orb/orb-grid-demo.json results/campaigns/orb-reprise-01 --detail Summary --workers 2 --checkpoint results/journals/orb-01 --progress
```

**Journal local.** Un seul rédacteur ouvre `qf.journal.v1`. Chaque tentative ouverte est consignée dans `attempts/`. Chaque lot est une campagne v1 autonome dans `batches/` avec son `index.json` qui relie ordinal et TrialId au numéro local. Une entrée immuable dans `catalog/` conserve les bornes, compteurs et empreintes. La tête `catalog.json` conserve le cumul, son empreinte et l'état de clôture. L'écriture par renommage suppose un système de fichiers local. Le journal et la vue finale consomment tous deux de l'espace disque. Les dossiers partiels sont ignorés et peuvent subsister après un arrêt brutal.

À la reprise, conserver le plan exact et son chemin, le protocole, le détail, les séries, les sources, les données et les binaires. Le nombre de travailleurs et le budget peuvent changer. Le programme reparcourt les blocs, contrôle les identités et les deux flux et réintègre un lot publié avant la mise à jour du catalogue. Un lot inachevé est recalculé en entier. Les échecs métier publiés sont conservés. Une perte de lot déjà catalogué, un doublon ou un écart arrête la reprise. Ne jamais corriger manuellement le journal. Préserver les pièces pour diagnostic et, si nécessaire, redémarrer dans un nouveau dossier. La clôture atteste de la couverture du plan, y compris les refus et les essais incomplets. La campagne globale est publiée séparément après contrôle exhaustif. Un journal clos permet une nouvelle consolidation vers un autre chemin libre.

**Mémoire et temps.** À chaque lot le coordinateur réserve le tas managé observé, avec un minimum de 32 Mio, et le tampon. Les réserves initiales par travailleur en Summary ou Trades sont de 16 Mio sur ORB, 32 sur ICT, 64 sur Ichimoku. Full les double. La relecture demande au moins une réserve. Ce calcul limite la concurrence. La préparation, les allocations temporaires, la désérialisation d'une trace et la mémoire native peuvent faire dépasser le budget au processus. Une sortie doit encore tenir en mémoire pendant sa création et sa publication. Le nombre d'emplacements occupés par les calculs et les résultats en attente est borné. Un résultat lent en tête de file peut limiter le débit.

`diagnostics.effectiveWorkers` indique le maximum admis en simulation, zéro si tout a été repris. `execution` détaille notamment les essais calculés, les reprises et les sorties passées sur disque. Comparer `totalMs`, de la lecture du plan jusqu'à la publication. `simulationMs` mesure l'attente de calcul et de projection côté coordinateur. Elle peut se superposer aux écritures des autres essais et ne mesure aucune somme de temps CPU.

Le [banc de mesure](../../tools/benchmarks/MeasureParallel.cs) compare les deux flux ordonnés et leurs empreintes à un travailleur, sur les mêmes données fictives que le profilage des niveaux. Exécuter après compilation Release, vers une destination libre.

```powershell
dotnet run --file tools/benchmarks/MeasureParallel.cs --artifacts-path .cli/measure-parallel -- results/parallel-essai-01
```

Chaque mesure utilise un processus neuf. Le cache disque peut évoluer entre passages. La médiane de trois passages en ordre variable sert pour Summary à 100 et 1 000 points avec 1, 2, 4 et 8 travailleurs. Les contrôles Trades et Full à 100 points ont un passage à 1 et 4. La lecture de contrôle est hors chronométrage. Voir les [mesures de parallélisme](../architecture-backtests.md#mesures-de-parallélisme).

### Explorer une grille ORB synthétique

La commande `explore` exécute un [plan JSON](../../configs/examples/orb/orb-grid-demo.json) de version `qf.orb-grid.v1`. Elle utilise le profil à horaires fixes de `DemoCsv`. Ce profil attend des observations fictives au format du CSV de démonstration. La nature de la campagne est toujours `Synthetic`. Ne pas lui fournir une série historique réelle.

```powershell
dotnet run --no-build --project src/QuantForge.Console -- explore configs/examples/orb/orb-grid-demo.json results/campaigns/grille-01
dotnet run --no-build --project src/QuantForge.Console -- campaign-read results/campaigns/grille-01 ORB
dotnet run --no-build --project src/QuantForge.Console -- campaign-detail results/campaigns/grille-01 1
```

Le plan désigne le protocole, la configuration de référence, les options et les observations par leurs chemins depuis la racine. Seuls deux axes sont ouverts. Pour chaque seuil de cassure en ticks dans `triggerTicks`, le moteur parcourt dans l'ordre tous les seuils de volume relatif dans `minimumRelativeVolume`. Les valeurs doivent être positives et distinctes sur chaque axe. Une liste vide, un doublon numérique ou un champ inconnu invalide le plan. L'amorçage et la plage de cinq minutes restent communs à tous les essais. Les entrées hebdomadaires et les plans intrajournaliers sont exclus de ce profil.

Le CSV est décodé une fois et copié dans un bloc privé. Chaque simulation recrée ses indicateurs, son compte et son moniteur de risque. Les groupes de 64 essais bornent la matérialisation des paramètres. Le nombre de travailleurs et le journal de reprise sont configurables. En mode compact, les mesures sont cumulées pendant la simulation. Les empreintes des fichiers sont vérifiées avant publication.

Le [plan de parité](../protocoles/orb/protocole-orb-grille-v1.md) demande les séries par séance (`includeSessions`) et les traces natives (`includeTrace`). Ces deux options sont facultatives et désactivées par défaut. La trace conserve le JSON du mode ORB Backtest. Voir le [scénario ORB fictif](../protocoles/orb/historique-synthetique.md). Le détail contient la configuration effective dans `parameters.config`, les coûts dans `parameters.options`, la fenêtre UTC, la série éventuelle, la base du drawdown et les indices des axes à partir de zéro dans `parameters.trial`. L'identifiant affiché, par exemple `orb-2-1.25`, désigne deux ticks et un volume relatif minimal de 1,25.

Le manifeste `qf.plan.v1` identifie les fichiers communs, le code, les binaires et le protocole. Pour cette commande, `configSha256` identifie la configuration effective sérialisée en JSON compact, avec les décimaux normalisés. Le fichier de référence est identifié séparément sous `baseConfig`. L'empreinte du rapport reste absente sans trace. Dans `parameters.trial.key`, `evaluationId` est indépendant de l'ordre des axes et du niveau de détail. `trialId` inclut le plan et l'ordinal à partir de 1. Les durées de préparation, de simulation et de bout en bout sont en millisecondes et restent hors des identités.

### Rejouer une grille ICT

La grille nécessite les partitions locales et les statuts. Choisir une destination libre.

```powershell
dotnet run --no-build --project src/QuantForge.Console -- explore configs/ict/parameterGrids/ict-grid-long.json results/campaigns/ict-grille-01
```

La commande `explore <plan.json> <nouveau-dossier>` exécute une grille de version `qf.ict-grid.v1`. Le [plan des douze blocs](../../configs/ict/parameterGrids/ict-grid-long.json) conserve le [protocole historique](../protocoles/ict/protocole-ict-long.md) et les quatre configurations d'origine. Les quatre comptes sont réinitialisés à chaque bloc.

| Champ | Règle |
| --- | --- |
| `stage`, `protocol` | Nature déclarée `Synthetic` ou `Historical` exploratoire, et chemin du protocole. |
| `blocks` | Liste ordonnée de blocs mono-échéance. Chacun porte un identifiant, le contrat, le CSV, les séances, le manifeste de partition, le manifeste et le répertoire des statuts. |
| `profiles` | Liste ordonnée de fichiers de compte identifiés. Chaque profil lie le budget, les plafonds journaliers et hebdomadaires, les coûts et le verrou. Les profils doivent être distincts et partager la règle de lacunes. |
| `entries` | Liste facultative de variantes nommées des paramètres d'entrée. Sans cette liste, le moteur reprend les seuils de l’expérience individuelle. |
| `includeTrace`, `includeSessions` | Désactivés par défaut. Activer les deux pour l'audit de parité. |

Un exemple de liste `entries` pour un plan synthétique distinct figure ci-dessous. Le seuil ATR est en points ES. Les distances de mèches sont des multiples de l'ATR. Les objectifs de 1R et 3R sont imposés par la politique de sortie. Chaque variante est croisée avec chaque profil dans chaque bloc.

```json
[
  { "id": "base", "parameters": { "minimumAtrPoints": 0.5 } },
  { "id": "filtre", "parameters": { "minimumAtrPoints": 1.0, "wickDistanceAtr": 2, "oppositeWickAtr": 3 } }
]
```

Le parcours individuel et la grille partagent le contrôle de partition, de calendrier et de statut. Un refus de ce précontrôle empêche la publication. Le moteur décode les bougies une fois par bloc. Chaque essai reconstruit son agrégateur de contexte, ses fenêtres M5, son compte et ses contrôles de risque. L'amorçage compte dans la couverture. Une erreur de lecture tardive reste visible à son rang pour conserver le préfixe et les engagements. L'arrêt distingue la dernière borne entièrement traitée de l'instant estimé d'échec. Les séances inachevées sont exclues de la série. Le net final d'un essai incomplet reste absent.

Les paramètres effectifs figurent dans `parameters.config` et `parameters.entry`. Le champ `configSha256` de la ligne couvre ces deux ensembles. Le rôle `config` du manifeste désigne les octets du fichier de compte. Les autres pièces et les identifiants suivent le format de campagne. Les traces reprennent l’enveloppe du mode ICT `Replay`, dont le chemin absolu du calendrier. Déplacer le dépôt peut donc produire un écart de chemin, signalé par le contrôle strict.

### Rejouer une grille Ichimoku

Le plan utilise le CSV local 2021–2023. Les dix profils sont déclarés dans le plan. Choisir une destination libre.

```powershell
dotnet run --no-build --project src/QuantForge.Console -- explore configs/ichimoku/parameterGrids/ichimoku-grid-es.json results/campaigns/ichimoku-grille-01
```

La commande `explore <plan.json> <nouveau-dossier>` lit un plan de version `qf.ichimoku-grid.v1`. Le [plan historique ES](../../configs/ichimoku/parameterGrids/ichimoku-grid-es.json) et le [protocole de parité](../protocoles/ichimoku/protocole-ichimoku-parite.md) illustrent son utilisation.

Déclarer `stage` (`Synthetic` ou `Historical`), `protocol`, `command`, `data` et une liste ordonnée `profiles`. Chaque objet contient un identifiant unique `id` et le chemin `settings` des options individuelles. Deux configurations effectives identiques sont refusées. Les champs suivants dépendent du parcours. Les contrôles et les preuves sont ceux de l’expérience individuelle.

| Identifiant interne du champ `command` dans les plans v1 | Champs complémentaires requis |
| --- | --- |
| `ichimoku-replay`, `ichimoku-csv-observed` | Aucun. Respectivement minutes JSON strictes ou CSV sous calendrier observé exploratoire. |
| `ichimoku-csv`, `ichimoku-csv-v1` | `sessions`, `rolls` |
| `ichimoku-csv-v1-diagnostic` | Champs précédents plus `statusDirectory`, `statusManifest` et `coverageAssumption` valant `AssumedCompleteSourceNoTrades`. |
| `ichimoku-csv-v1-provenance`, `ichimoku-csv-v1-resolved`, `ichimoku-csv-v1-equal-events` | Champs du diagnostic plus `normalizedDirectory` et `rawDirectory`. |

Une grille contrôle et charge tout le bloc en mémoire. La politique de traitement des minutes ambiguës est figée par préparation et le stress exige un mode exploratoire. Chaque essai recrée les indicateurs, le compte et le curseur d'échéance. Le mode diagnostique d'interruption du flux reste réservé à l'adaptateur sans prélecture. Une erreur d'intégrité des données empêche la publication. Un échec du moteur sans rapport exploitable conserve son motif, sans inventer d'état du compte.

Les options `includeTrace` et `includeSessions` sont désactivées par défaut. La première conserve le JSON individuel avec ses preuves éventuelles. La seconde requiert `riskLimits` sur tous les profils. En cas d'engagement résiduel, le résultat est incomplet, le net final est absent et la série exclut la dernière séance potentiellement inachevée, conservée dans le compteur natif. Sans moniteur, le nombre de séances et le déclenchement du verrou restent inconnus. Les frais sont inclus dans le net. Le rapport individuel ne fournit ni frais ventilés ni drawdown maximal comparable à ICT.

### Importer des observations antérieures

Créer au préalable un dossier source contenant les paires rapport et manifeste natif à importer. Le nom `results/rapports-source` est un exemple.

```powershell
dotnet run --no-build --project src/QuantForge.Console -- campaign-import results/rapports-source results/campaigns/import-01
```

L'import énumère les fichiers `nom.manifest.json` du premier niveau en ordre ordinal et cherche `nom.json` à côté. Il contrôle le format `qf.experiment.v1`, la longueur et le SHA-256 du rapport avant lecture des mesures. Un rapport absent ou altéré produit un échec. Un JSON sans manifeste reste hors sélection. Un dossier sans manifeste est refusé. La nature enregistrée dans `metadata.stage` prévaut pour chaque expérience. Un dossier peut donc contenir plusieurs natures. L’argument de commande sert de repli aux anciens manifestes sans nature connue. En son absence la valeur est `Unspecified`. Une séance ORB `simulate` est toujours synthétique. Un conflit explicite ou une nature inconnue produit un échec sur la ligne concernée, puis l’import continue. À la lecture, les contradictions détectées dans les anciennes campagnes sont signalées sur la sortie d’erreur sans modifier les lignes. Ces vérifications portent sur les déclarations, sans authentifier le contenu économique.

Les chemins d'entrée déclarés par un ancien manifeste ne sont pas suivis. L’import indexe les fichiers JSON de `configs/` et de ses sous-dossiers en excluant les liens symboliques et jonctions. Pour chaque configuration, option ou liste de plans, il retient uniquement une correspondance unique par nom, longueur et SHA-256. Si le fichier est absent, ambigu, altéré ou illisible, la console avertit sur la sortie d’erreur. Les paramètres concernés restent inconnus. Les métriques vérifiées du rapport et les empreintes d’origine sont conservées. Les valeurs par défaut actuelles ne sont pas extrapolées aux anciens programmes. Aucun prix, binaire ni protocole d'origine n'est revalidé par cet import. Conserver les sources, rapports et manifestes originaux. Une empreinte permet de repérer une modification accidentelle et ne prouve ni authenticité ni absence de biais.

## Format local qf.campaign.v1

| Fichier | Rôle |
| --- | --- |
| `campaign.json` | Version, compteurs et SHA-256 des deux flux compressés. |
| `runs.jsonl.gz` | Une ligne par variante, ou une ligne d'échec si la commande n'a pas produit de mesures utilisables. |
| `evidence.jsonl.gz` | Une ligne par exécution avec paramètres disponibles, arguments ou origine, manifeste, empreinte de la ligne du plan et éventuelle trace en base64. Les inventaires de sources identiques consécutifs sont mutualisés à protocole et racine inchangés. |
| `index.html` | Tableau autonome sans réseau, avec compteurs globaux, recherche, tri, filtres et détails. Pour borner sa taille, le tableau interactif porte sur les 500 premières lignes au maximum, dans l'ordre du plan. |

La clé locale est le couple `job` et `index`, numéroté à partir de 1. Une commande d'étude peut produire plusieurs variantes. Les valeurs propres à la variante figurent alors dans `metrics.scenario` si elles existent. Les intitulés seuls peuvent être répétés.

- `campaign-read <dossier> [stratégie]` vérifie les empreintes puis écrit le flux complet en JSON Lines, avec filtre facultatif. Le rapprochement des compteurs se termine en fin de lecture. Toujours vérifier le code de sortie avant d'utiliser l'export. Le filtre de stratégie écarte les échecs sans mesures. Examiner aussi le bilan global.
- `campaign-detail <dossier> <job>` restitue le justificatif en JSON, inventaire de sources reconstitué. La recherche est séquentielle. Pour analyser tous les paramètres en masse, parcourir ensemble les deux flux triés par `job`.
- Une commande valide terminée sans échec ni interruption rend 0. Une erreur de données ou un essai incomplet rend 1. Une commande non reconnue ou une destination confondue avec une option rend 2. Une pause ou une annulation contrôlée de grille rend 3. Les erreurs d'entrée gérées sont localisées par essai et le plan continue. Pour retrouver aussi les lignes invalides, conserver le plan original. L'empreinte porte sur les octets UTF-8 de la ligne sans son séparateur.
- La publication se fait par renommage après fermeture des flux. Sous Windows, pour une campagne ou un lot, un refus d’accès ou un verrou temporaire peut entraîner cinq nouvelles tentatives de renommage, avec 775 ms d’attente cumulée au maximum. Le calcul ne recommence pas. Une destination existante est refusée. Une interruption du processus ou une panne d'écriture peut laisser un répertoire `.partial-…` non publié. Les plans JSONL et imports ne reprennent pas automatiquement. Les grilles peuvent être relancées explicitement avec leur journal vérifié.

### Interprétation

Une ligne complète sans opération reste dans le décompte. Une ligne incomplète peut contenir des mesures partielles et son net final est absent. Un échec reste distinct d'un résultat nul. Une mesure indisponible est représentée par `null` ou un champ optionnel absent. Les montants financiers affichés sont en USD. Le net comprend déjà les coûts appliqués par le moteur. Le budget de risque est un montant par entrée. Le verrou configuré et son déclenchement observé sont deux informations différentes. Le drawdown dépend des instants d'observation du moteur. Ne pas additionner des comptes réinitialisés.

Pour ICT, la part de contexte exploitable précède les filtres de signal, d'exposition et de risque. Pour des blocs disjoints, diviser la somme de `readySlots` par celle de `scheduledSlots`. Compter une seule fois les mêmes créneaux répétés entre budgets ou modes de verrou. Un calendrier hypothétique reste une hypothèse même lorsque toutes les séances prévues ont été traitées. Voir la [règle sur les lacunes](../protocoles/ict/regle-lacunes-calendriers.md).

## Capacité du stockage

```powershell
dotnet run --file tools/benchmarks/MeasureCampaign.cs -- 500000 results/campaigns/volume-01
```

Cet essai de charge génère des paramètres et des mesures fictives par flux, les écrit puis les relit et vérifie les décomptes. Il exclut prix, simulations, sources individuelles et traces. Son volume et sa durée ne prédisent donc pas le coût de 500 000 backtests. Le chemin générique campaign-run reste séquentiel. Les grilles typées permettent le calcul parallèle et la collecte compacte.

## Prochaine étape proposée pour l'exploration paramétrique

1. **Conserver les témoins.** Les trois adaptateurs ont été rapprochés des exécutions individuelles. Vérifier la parité à chaque modification des règles ou de la collecte. Préserver les [différences entre moteurs](../architecture-backtests.md).
2. **Dimensionner la campagne.** Mesurer le débit, le volume, la mémoire et le coût de reprise sur les données et le niveau prévus. Conserver les séries nécessaires aux comparaisons appariées.
3. **Définir les zones avant d'observer les résultats.** Fixer grille, échelle, voisinage, seuils minimaux de couverture et d'activité, coût de référence et scénarios dégradés. Sur une grille de deux paramètres ordonnés, prendre par exemple le centre et les huit voisins à un pas. Déclarer les bords et les trous. Traiter les paramètres catégoriels, notamment le verrou, en groupes séparés. Comparer à données, capital et risque identiques. Mesurer par bloc la médiane des nets, le pire drawdown, la part de voisins positifs et le nombre de points exploitables. Garder visibles les échecs et les zones sans transaction. Privilégier les ensembles contigus robustes aux coûts et aux périodes. Ces critères restent à figer dans le protocole de chaque étude.
4. **Contrôler la sélection.** Journaliser tous les essais et décisions successives, y compris les abandons. Sur les périodes de développement, choisir la zone et son représentant dans des fenêtres internes chronologiques. Tester ce choix sur le bloc suivant tenu à l'écart, sans chevauchement de positions ni accès anticipé. Prévoir un témoin et une correction des comparaisons multiples tenant compte de la dépendance temporelle, par exemple un rééchantillonnage commun par blocs du maximum des écarts au témoin. Vérifier la procédure sur des témoins synthétiques sans avantage. Une zone stable peut elle aussi être sélectionnée par hasard.
5. **Garder une évaluation indépendante.** Réserver 2026 à une éventuelle évaluation finale après audit et gel des décisions. Toute utilisation pour ajuster un paramètre change le statut de la période. Une validation prospective sur données reçues après gel reste une étape séparée. Aucune campagne actuelle n'autorise une exécution réelle.
