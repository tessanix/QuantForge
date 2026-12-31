# Variante diagnostique — interruptions intraminute

## Objet et statut

Cette fiche définit une variante de recherche distincte avant l’acquisition des extraits de transactions destinés à examiner les interruptions. Elle ne modifie ni le [protocole général](protocole-validation-ichimoku.md), ni le témoin, ni la [variante des séances et lacunes](variante-seances-lacunes-ichimoku.md). Les années 2021–2023 ont déjà été observées ; 2026 reste préservée. Aucun résultat économique ne découle de cette définition.

Les OHLCV Databento utilisés ici regroupent les transactions selon leur réception fournisseur `ts_recv`, tandis que les statuts portent une heure d’événement et une heure de réception. Ces horloges ne sont ni nécessairement égales ni la preuve d’une réception par notre système. Les statuts sont fournis au mieux des informations disponibles et les flux de trades et de statuts sont supposés complets dans la variante, sans que cette complétude soit démontrée. Conserver les horaires nanoseconde, source, contrat, identifiant, bornes et empreintes ; ne jamais déduire la chronologie de deux extrêmes d’une bougie.

## Règle envisagée, volontairement restrictive

Une bougie minute ne peut être retenue en mode diagnostique que si les conditions suivantes sont toutes établies ou explicitement admises comme hypothèses ; sinon le rejeu s’arrête sans performance complète :

1. La minute entière relève d’une séance et d’une échéance vérifiées. Les frontières de séance et les événements de réception tardive hors séance ne relèvent pas de cette règle.
2. Le dernier statut reçu au plus tard au début de la minute est `action=7`, `is_trading=Y`. Une seule interruption `action=1`, `reason=3`, `is_trading=N`, suivie d’une reprise complète `action=7`, `is_trading=Y`, est reçue strictement à l’intérieur de cette minute, dans l’ordre et avant la disponibilité de la bougie. L’étape intermédiaire `action=6`, `is_trading=Y`, est permise si elle précède la reprise ; tout autre état ou transition, statut contradictoire, interruption multiple, début avant la minute ou reprise à sa fin ou après est refusé.
3. Le manifeste relie les statuts et bougies au contrat, à leurs identifiants, bornes et hashes. La provenance et la couverture sont des déclarations à vérifier ; un hash ne les authentifie pas. Les preuves sont évaluées selon leur réception, sans utiliser un statut avant son arrivée. Une déclaration de complétude n’est pas une preuve que le flux est complet.
4. Aucun ordre en attente, position ni réservation n’existe au début du traitement de la bougie. Le moteur ne doit ni effacer un engagement ni inventer d’exécution. Si un engagement est actif, il s’arrête avant de traiter la barre ; un rejeu à la minute ne permet pas de trancher si les prix et les ordres se sont rencontrés avant ou après une suspension.
5. Si les conditions précédentes sont satisfaites et que l’état `Trading` de reprise a été reçu avant la décision, conserver la bougie originale pour les indicateurs et le pivot. Aucune décision ou exécution n’est émise à l’intérieur de la minute. Une décision à la disponibilité de la bougie reste soumise aux hypothèses normales de latence et aux règles de risque. Aucun prix synthétique n’est introduit et l’interruption n’est pas transformée en pause planifiée.

Ce scénario n’autorise pas à traiter comme équivalentes des interruptions franchissant plusieurs minutes, des états indéterminés, des suspensions multiples dans la même bougie, des événements hors séance ou une position engagée. Les vérifications fines des trades peuvent documenter un cas particulier mais ne prouvent pas le carnet, la priorité d’un ordre limite ou une exécution réelle. Tout changement de cette règle après consultation d’un résultat crée une autre variante.

## Vérification et limites

Avant toute utilisation historique : tests synthétiques sur interruption simple et résolue, statut tardif ou contradictoire, interruption qui traverse deux minutes, état non rétabli, événements multiples, identité et hashes modifiés, engagement actif et absence d’engagement, interaction avec une lacune et une liquidation, et absence de fuite temporelle. Revue indépendante. Rapporter tous les refus, instants des statuts, état des engagements et hypothèses ; ne pas effacer l’échec pour obtenir un résultat complet. Le calendrier complet, les dates de transaction et les horaires connus avant décision doivent encore être sourcés indépendamment.
