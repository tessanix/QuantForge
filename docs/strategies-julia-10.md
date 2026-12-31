# Vague 10 — Fiches de reconstruction

Chantier B en cours. Ces fiches décrivent les sorties sauvegardées et le code actuellement lisible dans l’archive Julia. Une association marché, dossier et identifiant désigne un candidat. Les paramètres restent à confronter aux tables binaires historiques. Voir [l’audit](audit-julia-10.md) avant de comparer les performances.

## Ichimoku sans pondération, essai 15

Sources sous `Tessan_Ichimoku_strategy/trades_visualisation_and_analysis`, cellules numérotées depuis zéro. Les cellules 1, 6 et 35 de `Combined_result_analysis.ipynb` indiquent les chemins, la sélection et l’export. Les colonnes individuelles proviennent des sorties HTML des notebooks `<marché>_result_analysis.ipynb`. Les dates désignent les bornes demandées.

| Marché et ID | Dossier sous trade_datas | Période | Cellule | Trades | Net affiché en points |
|---|---|---|---:|---:|---:|
| ES 53 | 2025-07-09T20-47-28.395 | 05/02/2013 – 28/04/2025 | 9 | 3 950 | 348,02 |
| GC 5532 | 2025-07-10T08-08-57.196 | 24/04/2014 – 28/04/2025 | 7 | 4 221 | 304,14 |
| CL 4570 | 2025-07-10T18-55-13.615 | 05/08/2013 – 28/04/2025 | 10 | 3 061 | 241,20 |
| NQ 27246 | 2025-07-10T11-54-15.446 | 27/06/2013 – 27/06/2025 | 8 | 3 565 | 199,75 |

L’export local `real_time_strategy_config.json` porte l’empreinte SHA-256 `033E3789016628937CFA836B8C26E4CBF00180E8D93D4B2C3D3D6EC83BAB33F5`. Les seuils, couples stop/objectif et décalages visibles concordent avec les quatre lignes. Les horaires sont tronqués dans certains tableaux. Garder l’export comme source complémentaire. Les cellules de chargement contiennent aussi des affectations plus récentes.

### Signal et exécution observés

1. Du lundi au vendredi, arrondir l’heure de la minute à la demi-heure inférieure. Vérifier la plage autorisée et exiger un ATR minute strictement supérieur au minimum. Les heures de l’export se rapportent aux horodatages du fichier, dont le fuseau reste à confirmer.
2. À l’achat, la clôture dépasse le nuage minute et les deux bornes SSB M5 et M15. L’ouverture est au plus au niveau de chacune des lignes Kijun et Tenkan, la clôture les dépasse et la Tenkan ne baisse pas. Inverser les comparaisons à la vente. La clôture doit aussi être hors du nuage lu 26 rangs plus tôt.
3. Contrôler les distances aux Kijun M1 et M15. Un ratio négatif désactive le filtre correspondant. Sinon exiger une distance strictement inférieure au produit du ratio, de la distance entre pivots et de l’ATR de la période. Avec un seul pivot, employer sa distance à la clôture. Les pivots utilisent le groupe journalier précédent après décalage de deux heures.
4. Exiger une résistance à l’achat ou un support à la vente. L’objectif doit rester strictement en deçà du pivot, sauf dispense selon le seuil ATR du filtre. La méthode 1 dispense quand l’ATR est inférieur ou égal au seuil, la 2 quand il le dépasse. Appliquer ensuite l’inversion horaire éventuelle. La présence du filtre de clustering optionnel dans les sources actuelles ne prouve pas son activation en juillet.
5. Choisir la classe par seuils stricts croissants, une égalité passe à la classe suivante. Ancrer stop et cible à la clôture. Pour un décalage positif, attendre un meilleur prix, ce qui réduit le risque en ticks et augmente la distance à la cible. À zéro, le moteur suppose la clôture accessible immédiatement. La future version causale doit attendre un prix observable après décision.

| Marché | ATR minimum et quatre seuils en unités de prix | Stop/objectif par classe en ticks | Décalages en ticks | Attente en min |
|---|---|---|---|---:|
| ES | 0,3 puis 0,8 / 2 / 2,3 / 6 | 40/30 · 50/40 · 70/40 · 80/80 · 60/80 | 1 / 2 / 8 / 6 / 0 | 10 |
| GC | 0,3 puis 1,3 / 2,3 / 3,3 / 6,8 | 70/40 · 70/60 · 75/70 · 55/80 · 60/80 | 0 / 4 / 5 / 0 / 4 | 30 |
| CL | 0,004 puis 0,025 / 0,03 / 0,055 / 0,07 | 35/35 · 70/60 · 65/40 · 70/55 · 70/90 | 2 / 2 / 4 / 2 / 2 | 10 |
| NQ | 1,3 puis 1,9 / 3 / 6,3 / 10 | 60/25 · 80/90 · 80/70 · 90/110 · 80/100 | 6 / 6 / 6 / 0 / 6 | 20 |

Les heures ci-dessous couvrent chaque heure entière citée, y compris les deux demi-heures. Le délai de sortie s’ajoute à la fin de la dernière heure autorisée.

| Marché | Sens normal | Sens inversé | Délai en min | Ratios Kijun M1 / M15 | Méthode pivot et seuil |
|---|---|---|---:|---|---|
| ES | 7, 12, 16, 17, 18 | Aucun | 100 | −1 / −1 | 1 à 4 |
| GC | 8, 15 | 6, 9, 11, 13, 16, 17 | 140 | 0,55 / −1 | 1 à 1 |
| CL | 9, 10, 11, 15, 16 | Aucun | 60 | −1 / −1 | 2 à 0,035 |
| NQ | 11, 15, 16, 17, 18 | Aucun | 100 | 0,55 / 0,55 | 1 à 16 |

Les sorties associent stop, cible, déplacement après quasi-contact, paliers de progression, franchissements Tenkan et liquidation horaire. Il reste à spécifier leur priorité sur des trajectoires ambiguës et à rapprocher les valeurs de l’export des tables d’origine. Sources sous `src`, `no_weights_method/EntryManager.jl` 30–210, `no_weights_method/BacktestRunner.jl` 113–178 et 212–313, `PositionManager.jl` 168–390.

## ICT New York, ES 3639 et NQ 42

Dans `ICT_strategy/backtest_results_vizualisation`, cellules 1 à 3 des notebooks ES et NQ. Période demandée du 5 février 2013 au 26 septembre 2025. Les valeurs nettes sont des sommes de pourcentages calculés sur des bases variables. La sortie ES sélectionnée ne conserve pas de compteur d’exécution.

| Paramètre | ES 3639, essai 25 | NQ 42, essai 9 |
|---|---|---|
| Dossier | 2025-10-08T06-50-52.658 | 2025-10-08T07-49-27.555 |
| Nombre maximal de sommets et de creux par type | 4 | 5 |
| Fenêtre M5 | i−20 à i inclus | i−20 à i inclus |
| Tolérance de tendance / seuil de changement de direction | 0 / 0,0002 | 0 / 0,0001 |
| ATR M5 minimal strict, unités de prix | 0,5 | 3,5 |
| Objectifs en multiples du risque initial R | 1 ou 3 | 1 ou 2 |
| Déplacement du stop | Cible 1R seulement, au-delà de 70 % du chemin, protéger 20 % de la cible | Aucun |
| Trades / somme nette affichée | 3 588 / 1 108,30 | 3 126 / 973,94 |

1. Utiliser l’heure de New York. Une entrée admise par plage, de 10 h à avant 14 h puis de 14 h à 16 h incluses. Le code teste l’heure de début M5. La liquidation utilise la clôture de la première bougie admissible horodatée à partir de 16 h 40. Vérifier la remise à zéro des deux indicateurs de plage, qui intervient hors session après le filtre ATR.
2. Lire uniquement une journée terminée pour la version causale. Si la mèche inférieure dépasse 1,7 fois le corps et 1,7 fois la mèche supérieure, biais haussier. Inverser pour le biais baissier. Sinon suivre le corps, sauf corps non nul avec deux mèches dépassant 1,7 fois sa taille, auquel cas reprendre le sens du corps précédent. Rejeter le biais neutre.
3. Détecter les retournements M5 par changement directionnel. Exiger deux sommets et deux creux au minimum. Le code parcourt les couples en remontant et cumule séparément les indices de hausse et de baisse. Il retient le premier sens complet, avec priorité haussière en cas d’égalité.
4. À l’achat, exiger un biais haussier et une correction M5 baissière. Sur le bloc H4 en formation ancré à 18 h, le plus bas doit être sous l’ouverture, la clôture M5 à plus de deux ATR du bas et la mèche supérieure sous trois ATR. Dépasser le dernier sommet ou l’avant-dernier creux M5. Inverser pour la vente avec une réserve importante.

**Écart de symétrie.** Dans `ICT_strategy/src/EntryManager.jl` 333–354, la vente calcule la cassure puis teste une seconde fois la condition de mèche. Elle peut donc entrer sans cassure. Conserver cette différence dans le descriptif historique et traiter l’exigence de cassure vendeuse comme une variante distincte.

5. Mesurer R entre la clôture M5 et l’extrême adverse H4. Rejeter une distance nulle ou négative. Comparer les distances disponibles vers les extrêmes favorables de la semaine précédente, de la journée précédente et depuis minuit. Choisir le grand objectif si un niveau le permet, sinon le petit si possible, sinon refuser. Les références journalières historiques sont affectées par la fuite documentée.
6. Décalage d’entrée nul. Reporter les distances sur l’ouverture M5 suivante. Le tick vaut 0,25 unité de prix pour les deux instruments dans ce modèle. À 50 000 USD le budget théorique vaut 250 USD. Le code choisit le contrat entier standard ou micro qui approche le mieux le budget sans le dépasser. Rejeter une quantité nulle.

Sources sous `ICT_strategy/src`, `EntryManager.jl` 38–151 et 155–360, `BacktestRunner.jl` 17–25, 82–92 et 152–379, `PositionManager.jl` 87–150 et 317–352.

Avant portage, confirmer les journées autorisées pour chaque essai ICT, le fuseau Ichimoku et les règles de sortie. Construire des exemples synthétiques aux seuils exacts. La qualification historique et la validation prospective restent ouvertes.

## ES 53 — première version C# sur exemples synthétiques

Le lecteur Infrastructure EsMinuteCsv.Parse consomme les lignes de File.ReadLines avec l’en-tête « datetime;open;high;low;close;volume ». L’appelant précise le fuseau du CSV et si l’heure indique la fin de minute. Le lecteur refuse les heures ambiguës ou inexistantes et les doublons. Il suppose la minute disponible à sa clôture. Le fichier ES présent dans market_data couvre une période différente de celle de l’essai et ne fournit pas high_before_low. L’ordre des extrêmes reste inconnu.

### Hypothèse d’horodatage ES

Le propriétaire évoque une plateforme de prop firm connectée à Rithmic, provenance à confirmer. Le chemin ES commenté dans ICT_strategy/src/MultiProcessMain.jl (120–121) désigne le fichier présent, processed_ES_1m_2013-01-04_21-11__2025-09-26_21-11.csv. Le traitement commun (172–179) suppose UTC en entrée. Quatre sondages limités aux horodatages encadrent les changements d’heure américains de 2024.

| Dates | Dernière minute avant pause | Première après pause |
|---|---|---|
| 6 mars et 6 novembre | 21 h 59 | 23 h 00 |
| 13 mars et 30 octobre | 20 h 59 | 22 h 00 |

Avec UTC et une étiquette de début, les quatre interruptions correspondent à 17 h–18 h à New York. Retenir provisoirement TimeZoneInfo.Utc et timestampIsEnd = false pour ce CSV. Le notebook de prétraitement (lignes 956–959) part aussi de l’horodatage pour chercher la minute suivante, mais inclut sa borne finale. Ne pas reprendre cette inclusion.

Conserver provisoirement UTC aussi pour les fenêtres ES 53. Le moteur Ichimoku lit directement l’heure de la ligne. Son décalage de deux heures sert uniquement au regroupement des pivots, soit une coupure fixe à 22 h dans le fichier. Distinguer cette coupure de la reprise du marché. Le fuseau exact de l’archive de juillet 2025 et son identité avec le fichier disponible restent à établir.

IchimokuIndicators.Observe reçoit les Candle ES chronologiques, une séance précédente fournie par le calendrier et l’heure de décision. Le fuseau des règles horaires est explicite et distinct du fuseau source. L’appelant doit garantir que la séance de référence est la dernière séance complète. Une lacune exige une pause confirmée. Les agrégats partiels sont alors abandonnés. La première décision exige 78 blocs M15 complets puis une minute. La version causale utilise une moyenne simple des 14 amplitudes vraies avec clôture précédente, une projection de 26 bougies et les derniers blocs M5/M15 clos avant la minute. Ces conventions divergent du code Julia. Aucun filtre de clustering.

IchimokuEntry.Evaluate émet des niveaux théoriques. IchimokuExit.Observe suit une position déjà exécutée. Le pas est de 0,25 point. Après dépassement strict de 75 % de la distance au stop, une clôture favorable au-delà de 20 % de la cible protège cette fraction. Un franchissement favorable de Tenkan en gain autorise une extension de 7 ticks si la bougie est directionnelle et atteint 60 % de la cible, avant le cinquième franchissement. Après quatre extensions, les paliers stricts de 50 %, 70 %, 80 % et 95 % réduisent la distance au stop à 70 % puis 20 % de sa valeur courante, puis protègent 10 % et 50 % de la cible, sous réserve de la protection déjà activée. La liquidation est paramétrée au début de la minute de 20 h 40 dans le fuseau de stratégie et observée après réception. Les niveaux actifs à l’ouverture priment en cas de gap. Sans chronologie, une double touche ou un palier actif à franchir bloque le traitement.

Le raccordement à IntradayPlan et SimulatedBroker reste ouvert. Prévoir plusieurs décisions, les deux sens, l’attente de 10 minutes et une exécution au plus tôt après réception. Fixer la priorité à l’expiration, la convention des minutes ambiguës, les arrondis au tick, la marge, les frais par contrat et le glissement avant tout calcul en USD. Les tests ne simulent ni solde ni rentabilité.
