# Vague 9 — retour vers le VWAP

## Hypothèse

Après un éloignement sous le prix moyen pondéré par le volume, une première reprise pourrait annoncer une poursuite du rebond. Le test isole le signal acheteur. Le moteur partagé applique les horaires, le classement, les frais, le dimensionnement, le stop et la liquidation. La stratégie ne vend pas automatiquement au retour au VWAP.

## Calcul à chaque minute terminée

Pour un seul titre, repartir de zéro à chaque ouverture régulière à 9 h 30 à New York. Accumuler les minutes de séance validées, dans l’ordre et dès leur disponibilité, y compris celles qui précèdent la fenêtre d’entrée. Le moteur calcule la moyenne pondérée par les volumes des prix typiques (haut + bas + clôture) / 3. Ce VWAP en USD est une approximation à partir des bougies. Le VWAP exact nécessiterait le détail des prix et volumes des échanges ou un VWAP minute fiable.

La bande basse vaut VWAP × (1 − distance). Les trois distances sont prédéfinies.

| Variante | Distance |
|---|---:|
| 0, référence | 0,50 % |
| 1, rapprochée | 0,25 % |
| 2, éloignée | 0,75 % |

La clôture précédente doit être inférieure ou égale à la bande calculée à cet instant. La clôture courante doit dépasser à la fois la clôture précédente et la nouvelle bande basse, tout en restant strictement sous le VWAP courant. La hausse obligatoire empêche qu’une baisse de la bande suffise à déclencher le signal. Une minute de volume nul interrompt la confirmation sans modifier les cumuls. La première minute ne peut pas produire de signal.

Une décision utilise uniquement des bougies déjà reçues. L’exécution éventuelle intervient au plus tôt à l’ouverture suivante selon la convention de simulation. Une baisse persistante ou un rebond déjà consommé au prix d’entrée peuvent annuler l’intérêt économique de la reprise observée.
