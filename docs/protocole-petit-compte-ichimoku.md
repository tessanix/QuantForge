# Protocole exploratoire — capitaux et plafonds de risque Ichimoku ES 53

## Objet, statut et données

Protocole défini avant le rejeu de cette grille. Il ne modifie ni le témoin ni le protocole de validation et ne constitue pas un conseil, un barème de courtier ou une validation prospective. Les années 2021–2023 ont déjà servi à la recherche et aux choix ; 2026 reste fermée. Le capital proposé par l'utilisateur est 2 000 EUR ; pour cet exercice le taux purement illustratif est fixe : 1 EUR = 1,10 USD, sans conversion, coût de change, intérêt ou variation de change simulés.

Les prix sont ceux du fichier local ES 2021–2023 déjà utilisé, SHA-256 `034f859cc56f31dc55cc1aa07941874268c3c098f4f3920da19ee19f6977e496`. Le mode `ichimoku-csv-observed` reprend les hypothèses du témoin : disponibilité à la clôture, échéances et ajustements inconnus, pauses déduites, ES comme proxy MES, fills hypothétiques, aucune marge de maintenance ou liquidation de courtier, calendrier non certifié. Les interruptions intraminute et liquidations tardives non résolues affectent potentiellement les résultats. Les scénarios ne sont pas un historique vérifié. Aucun accès à un compte réel.

## Grille fixée

Trois capitaux initiaux fixes : 2 200, 5 500 et 11 000 USD, soit respectivement 2 000, 5 000 et 10 000 EUR au taux illustratif. Trois plafonds de risque par ordre : 1 %, 2 % ou 5 % du capital initial, convertis en USD une fois au démarrage ; ils ne sont pas recalculés sur le solde. Ce sont des valeurs d'étude, non des recommandations. Le risque du moteur inclut distance au stop, glissement de sortie et frais supposés ; un gap peut dépasser le plafond. Un signal refusé ne représente aucun trade.

Chaque couple est rejoué intégralement avec les trois profils suivants, soit 27 rejeux. En USD par contrat aller-retour, et ticks de 0,25 point à la sortie uniquement :

| Profil | Marge MES / ES | Frais MES / ES | Glissement sortie | Statut |
| --- | --- | --- | --- | --- |
| A | 1 000 / 10 000 | 1 / 4 | 1 tick | Hypothèses du témoin, pas des tarifs réels |
| B | 1 000 / 10 000 | 4 / 16 | 4 ticks | Stress fictif combiné, pas estimation du courtier |
| C | 3 000 / 30 000 | 1 / 4 | 1 tick | Stress fictif de marge, pas une valeur contractuelle |

La marge de 3 000 USD est volontairement supérieure au capital de départ de 2 200 USD ; elle sert à examiner l'absence de capacité dans cette hypothèse, non à affirmer une exigence applicable à l'utilisateur. L'exigence effective dépend du produit, du courtier, du compte, du moment et des horaires ; elle doit être vérifiée séparément. Les positions ouvertes ne font l'objet d'aucune réévaluation de marge de maintenance ; les montants de marge ci-dessus sont constants sur tout le rejeu.

Le moteur choisit automatiquement ES ou MES selon le risque total admissible et la marge disponible ; un compte doté de davantage de marge peut donc sélectionner ES. Aucun scénario n'est supposé limité à MES : ventiler contrats et quantités réellement sélectionnés.

Les 27 scénarios n'ajoutent pas de plafond journalier/hebdomadaire ou de verrou de drawdown : ils ne prétendent pas contrôler ces risques. Trois contrôles complémentaires sont définis avant exécution : A-2 200 USD-5 %, B-2 200 USD-5 % et A-5 500 USD-2 %, avec limite quotidienne de 220 USD, hebdomadaire de 440 USD et drawdown verrouillant de 20 % du sommet. Ces montants sont fixes et illustratifs, pas des pertes maximales garanties ; le suivi s'effectue à la clôture des minutes, et le verrou de drawdown persiste jusqu'à la fin du rejeu. Les sorties de protection restent possibles. L'ajout d'un verrou modifie les entrées ultérieures ; ne pas combiner des résultats après coup.

Un témoin de contrôle distinct, mêmes paramètres que `configs/ichimoku-synthetic.json`, est rejoué avec le binaire actuel et comparé au rapport témoin historique avant de considérer les autres chiffres. Si les transactions et montants diffèrent, tous les résultats de cette grille sont qualifiés de variante du moteur courant et l'écart est documenté. Les mêmes binaires, configuration de stratégie et données doivent être utilisés sur tous les scénarios ; toute modification détectée interrompt la campagne. Chaque scénario a son propre fichier de configuration et rapport, créés sans écrasement.

## Mesures et interprétation

Pour chaque scénario : capital et budgets initiaux, profil, nombre de signaux, refus par motif, opérations effectivement closes, quantités et contrats, net USD, profit factor quand défini, valeur finale, état ouvert éventuel, drawdown réalisé après clôtures et, si disponibles, motifs et nombre de suspensions. Mesurer les mois et trimestres UTC positifs, négatifs et nuls, en incluant les périodes sans opération. Les mois et trimestres ne sont pas statistiquement indépendants. Distinguer résultat brut de frais et coûts fixes non modélisés, sans supposer revenu régulier. Ne pas classer artificiellement comme rentable un scénario avec zéro opération ; indiquer que le profit factor est indéfini sans perte ou sans opérations.

Comparer les résultats pour apprécier faisabilité sous hypothèses, sans optimiser les paramètres sur ces données déjà observées. Une trajectoire profitable ne démontre ni les fills ni le futur ; les frais et marges réels, la validité du calendrier, les positions lors d'une suspension et l'historique MES restent à établir avant toute décision d'emploi. Préserver tous les anciens fichiers et résultats.
