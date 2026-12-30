# Vague 9 — repli dans une tendance haussière

## Hypothèse

Après un repli vers une moyenne mobile, une clôture qui repasse au-dessus de cette moyenne pourrait annoncer une reprise de la hausse. Les trois variantes sont fixées avant comparaison. Aucun réglage ne repose sur les rendements de 2023.

## Données et chronologie

Une instance de TrendPullback accompagne un seul symbole pour une séance. Toutes les minutes régulières validées sont observées dans l’ordre dès 9 h 30 à New York, y compris avant le début de la fenêtre d’entrée. Une minute non contiguë, de symbole différent ou dont la disponibilité ne coïncide pas avec sa fin provoque une erreur. Les données historiques supposent que les bougies sont disponibles sans retard ni correction ultérieure.

Les prix sont en USD par action et le volume en actions. Chaque moyenne mobile exponentielle (EMA) est initialisée avec la moyenne arithmétique des N premières clôtures de la séance. Les valeurs suivantes ajoutent à la moyenne précédente la fraction 2 / (N + 1) de l’écart entre le cours de clôture et cette moyenne précédente. Le VWAP est approximé par le cumul du prix typique (haut + bas + clôture) / 3 pondéré par le volume, divisé par le volume cumulé. Seules les minutes terminées interviennent.

## Décision

| Variante | Niveau de reprise | Confirmation de volume |
|---|---|---|
| 0, référence | EMA 9 | Volume courant positif |
| 1, repli profond | EMA 20 | Volume courant positif |
| 2, reprise avec volume | EMA 9 | Volume courant strictement supérieur à la minute précédente |

Les quatre conditions suivantes doivent être satisfaites.

1. À la clôture précédente, les deux EMA étaient initialisées et l’EMA 9 était strictement supérieure à l’EMA 20. La clôture était inférieure ou égale à son niveau de reprise.
2. À la clôture courante, l’EMA 9 reste strictement supérieure à l’EMA 20. La clôture dépasse le niveau de reprise actualisé.
3. La minute courante clôture strictement au-dessus de son ouverture et du VWAP actualisé.
4. Le volume confirme la reprise selon la variante.

Le premier signal est possible à la fin de la 21e minute. Un simple passage du plus bas sous une EMA ne suffit pas. Le moteur commun gère la fenêtre d’entrée, le classement, le risque, l’exécution à partir de l’ouverture suivante et les sorties. La stratégie ne réserve aucun capital. Les comparaisons de référence reprennent les coûts du portefeuille, soit 0,70 USD par aller-retour et 4 points de base du notionnel à l’entrée. Le signal seul ne permet pas de déduire une rentabilité.

## Vérification

Depuis la racine du dépôt, exécuter `dotnet test tests/QuantForge.Tests --filter FullyQualifiedName~TrendPullbackTests`. Les cas synthétiques couvrent les deux niveaux, la confirmation stricte du volume, le changement de direction, le VWAP, le rejet des minutes hors séquence et l’absence de répétition immédiate du signal.
