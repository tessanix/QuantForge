# Variante diagnostique — statuts à heure d'événement égale

## Objet et statut

Cette variante distincte examine une limitation identifiée après observation du 10 juin 2022 : plusieurs messages de statut portent la même heure d'événement et des réceptions ordonnées. Elle ne modifie pas le [protocole général](protocole-validation-ichimoku.md), le témoin ni la [variante intraminute stricte](variante-interruptions-intraminute.md). Les données et résultats 2021–2023 ont déjà été vus : ce n'est pas un test indépendant. Ce document est figé avant tout nouveau rejeu utilisant cette convention ; une modification ultérieure constitue une autre variante.

## Convention à tester

L'objectif est uniquement de déterminer si une bougie avec une interruption unique et résolue peut être employée **à plat**, après réception de tous les statuts nécessaires et à la clôture de la bougie. Le moteur refuse toujours une réservation, un ordre ou une position au début de la minute ; ce document n'autorise aucun remplissage pendant la suspension.

1. Une paire d'ouverture programmée `6/Y` puis `7/Y`, raison `1` et même `ts_event` à l'ouverture, peut être reconnue après réception du `7/Y` si les réceptions sont strictement ordonnées et dans la minute d'ouverture. Des instantanés ultérieurs `7/Y`, raison `1`, qui répètent exactement ce même `ts_event`, peuvent être acceptés comme répétitions. Tout message contradictoire associé au même événement, ou événement plus récent que le dernier statut retenu, impose le refus. Ne jamais utiliser un statut avant sa réception. L'ouverture doit toujours être attestée par le garde de statut et le manifeste ; le simple fait d'être `Y` ne suffit pas.
2. Pendant une interruption unique `1/3/N`, une indication `6/Y` et une reprise `7/Y` peuvent partager un `ts_event` si elles suivent toutes deux strictement l'arrêt selon l'heure d'événement, et que leurs réceptions sont strictement ordonnées après la réception de l'arrêt et avant la fin de la minute. La reprise n'est considérée reçue qu'à sa propre heure de réception. L'égalité des heures d'événement ne démontre pas l'ordre au marché ; elle est acceptée ici seulement comme convention de traitement de l'état reçu avant une décision à la fin de la bougie, sans exécution à l'intérieur de cette minute.
3. Les autres exigences de la variante stricte restent applicables : contrat et séance, couverture déclarée et empreintes, une seule interruption, horloges exactes, aucune frontière, lacune ou liquidation incompatible, et absence de tout engagement avant la bougie. Des transitions contradictoires, simultanéités de réception, état inconnu, interruption multiple, événement ou réception tardifs bloquent l'expérience entière.

## Limites et validation

La convention ne prouve ni l'ordre de marché à `ts_event` égal, ni la complétude du flux, ni un remplissage ES ou MES. Elle ne résout pas la position active du 10 juin 2022 et ne donne aucun droit de remplacer sa sortie. La réception fournisseur n'est pas une preuve de réception effective par la stratégie. Aucun tri rétrospectif des séances et aucune correction des résultats existants ne sont permis.

Avant emploi : tests synthétiques sur paire et répétitions cohérentes, contradiction, événements anciens ou plus récents, renversement ou égalité de réception, `ts_event` égal à l'arrêt, reprise tardive, frontières, engagement actif et absence d'engagement ; vérifier la non-régression du mode strict et faire relire indépendamment. Le rejeu complet reste conditionné aux dates et horaires CME, aux lacunes et au traitement des positions engagées.
