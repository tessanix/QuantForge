# LEAN — comparaison d'un stop franchi par un saut de prix

Scénario fictif du 10 mars 2026 avec 390 bougies minute construites localement. QuantForge et LEAN utilisent cinq actions achetées à 100 USD, un stop vendeur à 99,70 USD, puis une observation à 99,50 USD après ce seuil. Frais hypothétiques de 2 USD aller-retour sur chaque moteur, capital initial 2 200 USD.

| Mesure | LEAN | QuantForge |
|---|---:|---:|
| Entrée | 100 USD | 100 USD |
| Stop déclenché | 99,70 USD | 99,70 USD |
| Exécution en sortie | 99,50 USD | 99,50 USD |
| Frais | 2 USD | 2 USD |
| Capital final | 2 195,50 USD | 2 195,50 USD |

Exécuter depuis la racine `./integrations/LeanStopProof/Run.ps1`. La sonde réutilise les dépendances et deux fichiers de référence de LeanProof, avec vérification SHA-256 et téléchargement au besoin. Elle contrôle deux ordres et le capital final. Le test unitaire `LeanStopComparisonTests` reproduit les observations clés sur QuantForge. Aucun courtier ni marché réel.

Le résultat porte sur deux chemins simulés équivalents, avec quantité et stop choisis à l'avance. Il ne valide ni le scanner RVOL ni l'ordre complet de la stratégie, ni la gestion de liquidité, spread, partial fills ou latence. Les limites de sécurité des dépendances NuGet sont inchangées.
