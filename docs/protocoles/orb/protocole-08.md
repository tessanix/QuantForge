# Vague 8 — protocole exploratoire avant comparaison

Le résultat de référence 2023 est déjà connu. Les comparaisons restent exploratoires et ne sélectionnent aucun gagnant pour le réel. Ne pas consulter 2026. Aucune optimisation automatisée.

## Plan

Réutiliser les 120 lots et les limites du [profil de référence](../../../configs/orb/study2023/backtest-2023.json). Comparer le nombre de transactions et le résultat net du témoin au rejeu individuel réalisé avec les mêmes entrées et le même moteur. Les scénarios partagent uniquement les observations de marché validées. Recalculer le classement, le dimensionnement, le cash T+2, les suspensions et les transactions dans chaque essai. Ne jamais lever un verrou pour augmenter l'échantillon.

1. Coûts en USD aller-retour et points de base du notionnel à l'entrée. Décomposer zéro, 4 pb seuls, 0,70 seul, 0,70 + 4 pb, 2 seuls, 2 + 4 pb et 0,70 + 4 pb avec 1 puis 2 pb supplémentaires par côté. Le glissement modifie le prix d'exécution et le résultat brut. Les minima sont des approximations. Tester aussi 1 100 et 4 400 USD de capital, plafonds en euros et taille maximale inchangés.
2. Croiser liquidation à cinq minutes de la clôture, durée 60 minutes, stop suiveur, objectif 2R et deux distances alternatives (0,15 et 0,20 ATR) avec deux conventions de stop et deux niveaux de glissement (0 et 1 pb par côté). Le prix du stop hors gap est une hypothèse favorable. Le plus bas de minute est un stress. Les deux utilisent les mêmes données et les gaps restent traités à l'ouverture.
3. Étudier isolément un volume relatif minimal de 1,25 puis 1,5 et une marge de déclenchement de trois pas au lieu d'un. Garder les autres règles de référence.
4. Mesurer séparément la fréquence des signaux vendeurs. Ne pas additionner ces signaux aux résultats longs.

## Lecture

Mesure principale en USD nets sur l'année, incluant les jours suspendus. Comparer brut, frais, espérance nette, drawdown aux clôtures, mois positifs, date de suspension et nombre de transactions. Les transactions ne sont pas indépendantes. Les écarts ne sont pas des preuves statistiques. Une variante ne mérite une validation ultérieure que si elle reste positive avec le modèle pénalisant et le glissement supplémentaire, sans suspension de drawdown. Même dans ce cas, vérifier sur une autre période sans changer les réglages. L'univers rétrospectif et les hypothèses d'exécution limitent la généralisation.
