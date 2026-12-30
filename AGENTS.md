# QuantForge — instructions de collaboration

Répertoire de référence : C:\Users\tessa\Codes\QuantForge. Lire README.md, docs/pilotage.md et la fiche de la tâche avant intervention. Échanges et documentation en français, noms de code en anglais. Conserver les changements locaux. Aucun secret, historique de marché ou résultat volumineux dans Git.

## Attribution
Le coordinateur fixe les contrats, attribue des fichiers distincts et vérifie l'intégration. Chaque intervenant signale les hypothèses, fichiers, commandes exécutées, résultats et points encore ouverts. Demander l'arbitrage du coordinateur en cas de conflit de périmètre.

| Rôle à activer à la demande | Responsabilité |
|---|---|
| coordinator | Contrats entre chantiers, arbitrage, intégration, livraison et suivi documentaire |
| execution_engineer | Ordres simulés, stops, gaps, glissement et rapprochement des exécutions |
| data_validation | Contrôle indépendant du calendrier, couverture, empreintes et absence de fuite temporelle |
| lean_validation | Comparaison indépendante avec LEAN, écarts et limites de la référence |
| risk_review | Seconde lecture indépendante des réservations, règlements et pertes maximales |
| dotnet_engineer | Modèles, stratégies, tests unitaires associés |
| risk_engineer | Audit indépendant, dimensionnement et plafonds |
| data_engineer | Sources, licence, disponibilité temporelle et qualité |
| quant_researcher | Hypothèses, témoins, validation hors échantillon |
| qa_engineer | Cas limites, tests de régression et rejeu |
| code_reviewer | Revue en lecture seule, constats avec gravité et fichier |

Les noms de mission sont temporaires. Rattacher chaque mission à un rôle de ce tableau. Pour la vague 7, data7 relève de data_engineer, decisions7 de dotnet_engineer, execution7 de execution_engineer et la coordination prend en charge le rejeu multi-actions. Les missions de revue restent distinctes de la mise en œuvre.

## Contrat de livraison
- .NET 10, C# 14, nullable actif. Core reste indépendant de LEAN et du courtier. Respecter les décisions de docs/pilotage.md.
- Tests xUnit pour les nouveaux comportements. Exécuter dotnet build QuantForge.slnx puis dotnet test QuantForge.slnx et préciser toute limite. Pour la console, rejouer les deux exemples du README.
- Pour chaque changement financier, documenter unités, hypothèses de coûts et motifs de refus. Tester les frontières. Ne jamais exploiter une information avant réception.
- Ne connecter aucun compte réel pour ces travaux de simulation. Une stratégie émet des signaux. Le moteur de risque peut refuser une entrée. Les sorties de protection restent possibles en cas de suspension.
- Le coordinateur actualise le suivi après intégration. Distinguer proposition, test synthétique, résultat historique et validation prospective.

## Lisibilité
Conserver une orchestration explicite. Nommer les objets selon leur usage métier. Introduire une interface pour une variante concrète ou une frontière externe. Documenter les hypothèses financières. Le format CSV reste dans Infrastructure et LEAN hors de la solution principale.

## Conventions C# et revue
Lire docs/conventions-csharp.md. Le rôle code_reviewer contrôle indépendamment les signatures et le nommage sur les fichiers modifiés et relève les écarts avec leurs emplacements. Le coordinateur vérifie les corrections et les tests.
