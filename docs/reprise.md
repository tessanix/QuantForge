# Reprise QuantForge

## Démarrage

Depuis la racine du dépôt, lire [AGENTS.md](../AGENTS.md), le [README](../README.md), le [pilotage](pilotage.md), les [conventions C#](conventions-csharp.md) et la fiche du chantier. Échanges et documentation en français, code en anglais, CRLF. Vérifier les fichiers modifiés et non suivis avant intervention.

La solution .NET 10 se compile et se teste sans données privées ni résultats antérieurs. Utiliser les exemples synthétiques du README puis le [catalogue](guides/commandes.md). Les entrées commerciales autorisées restent dans `data/`. Préserver les données, les changements locaux, les secrets et les nouvelles campagnes. Ne pas relancer les notebooks ou les backtests de l’archive Julia.

Voir [l’organisation des sources et les renommages C#](architecture-backtests.md#organisation-des-sources) pour naviguer dans `src/`. Consulter le [plan des dossiers](guides/commandes.md#où-ranger-les-fichiers) avant d’ajouter des fichiers. Les dix scripts de recherche restants dans `tools/local/` conservent leurs anciens chemins et peuvent dépendre de rapports absents. Utiliser les [commandes de préparation ES](guides/commandes.md#préparer-et-contrôler-un-lot-databento-es) pour les nouveaux lots.

Le cache actions de référence est `data/raw/alpaca/sip/2023/`. Le vérifier avec `pwsh -NoProfile -File tools/acquisition/Fetch-2023.ps1 -VerifyOnly`. Les échantillons de statistiques ESH4 et ESZ2 restent nécessaires au [contrôle des dates de transaction](donnees/calendrier-cme.md). Pour les anciens extraits ES, suivre les [consignes de restauration](donnees/comparaison-databento-es.md#fichiers-des-diagnostics-ponctuels). Les axes des grilles et les paramètres sont conservés. Les chemins ont changé. Recréer les références avec la version courante avant un rejeu strict.

## Point de départ des recherches

Le dépôt conserve les règles, plans, profils et jeux fictifs de l’architecture actuelle. Aucune campagne antérieure n’est requise. Générer les nouvelles références avec les mêmes sources, binaires, données et protocoles que les essais à vérifier. Les rapports et justificatifs locaux vont dans `results/`, hors Git. Une campagne privée de ses justificatifs ne fournit plus de référence pour un rejeu strict.

Consulter les fiches [ORB](recherche/orb.md), [ICT](recherche/ict.md) et [Ichimoku](recherche/ichimoku.md), les [contrôles de parité](architecture-backtests.md#contrôles-de-parité) et les [règles de campagne](guides/campagnes.md). Distinguer chaque essai de sa [variante économique](guides/campagnes.md#regrouper-les-variantes-économiques).

## Limites et prochaine décision

Le capital envisagé est d’environ 2 000 EUR. Le marché et le courtier restent ouverts. Les simulations emploient des hypothèses de calendrier, de coûts et d’exécution. Aucune stratégie n’a de validation prospective. Ne connecter aucun compte réel.

Les données jusqu’en 2025 ont déjà participé à la recherche. Un nettoyage des fichiers ne rend pas les observations inédites. Préserver 2026 pour une éventuelle évaluation finale après audit et gel des décisions.

Le lot 6 reste à décider. Une piste consiste à éprouver sur données synthétiques la distinction entre plateau stable, pic isolé, zone inactive et lacune, puis à mesurer les fausses sélections sous l’hypothèse d’absence d’avantage.
