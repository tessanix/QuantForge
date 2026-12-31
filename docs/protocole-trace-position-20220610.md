# Protocole diagnostique — état avant interruption du 10 juin 2022

## Portée

Ce protocole est établi après observation du témoin et de l'extrait ES. Il prépare un contrôle technique de l'état simulé avant la minute interrompue ; il ne valide pas la stratégie, ne prouve aucun ordre MES réel et ne modifie aucun rapport existant. Les données 2021–2023 ont déjà été vues ; 2026 reste fermée.

## Règle de trace

Rejouer les données et le calendrier de l'échantillon Databento déjà utilisé, avec les paramètres du témoin. Lire uniquement les bougies nécessaires jusqu'à 12:29 incluse le 10 juin 2022 et les séances précédentes nécessaires au pivot ; aucune bougie débutant à 12:30 ou après ne doit être lue pour calculer l'état. Les heures et calendrier sont des hypothèses diagnostiques déjà connues, pas une preuve de disponibilité historique. La source et ses hashes doivent être conservés ; l'empreinte d'un fichier entier sert à l'identification, non de prix d'entrée dans le calcul.

Observer au plus une fois, après traitement complet de la bougie 12:29 à sa disponibilité 12:30 UTC, l'état immuable de l'exécution simulée : ordre en attente ou position, contrat et quantité réservés, stop et cible théoriques courants lorsqu'ils existent. La trace n'a aucun retour vers le moteur ; elle ne change ni les ordres, ni les signaux, ni les frais. Elle ne constitue pas un événement de marché ni une preuve de remplissage.

Comparer ensuite, séparément, les décisions et événements antérieurs déjà obtenus au rapport historique existant. Cette comparaison intervient après le calcul et n'alimente pas la trace. Si l'état n'est pas unique ou si le flux antérieur ne reproduit pas ces événements, refuser de conclure. Une cible retrouvée concerne uniquement ce rejeu et reste soumise aux hypothèses de calendrier, de disponibilité, d'exécution et de proxy ES/MES.

## Contrôles

Avant la trace historique : tests synthétiques du compte plat, ordre et position, niveaux initiaux et modifiés, disponibilité et unicité du callback, absence de lecture d'une bougie future et exception propagée. Comparer les résultats du moteur avec et sans trace, notamment frais et événements. Revue indépendante des signatures et de la causalité. Le résultat ne permet pas de franchir la suspension avec position et ne doit pas être annoncé comme une performance complète.
