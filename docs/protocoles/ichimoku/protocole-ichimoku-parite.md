# Contrôle de parité Ichimoku ES 2021–2023

## Objectif technique

Reproduire les rapports de la définition Ichimoku `Observed` avec le [plan des dix profils](../../../configs/ichimoku/parameterGrids/ichimoku-grid-es.json). Ce contrôle réutilise des données et des hypothèses déjà étudiées. Aucun classement de rentabilité, aucun choix de paramètres et aucune période prospective. Réserver 2026.

Partir de la [définition individuelle](../../../configs/ichimoku/experimentDefinitions/experiment-ichimoku-observed.json). Pour chaque profil du plan, créer une définition distincte en affectant son fichier `settings` au champ `config`. Générer les références avec `experiment-run`, puis exécuter la grille en Full sur les mêmes données et avec les mêmes binaires.

## Hypothèses figées

- CSV local `data/raw/local/ES-2021-2023.csv` en UTC, prix ES utilisés aussi pour MES, échéance inconnue. Journées observées délimitées à 22 h UTC, liquidation à 20 h 40 UTC. Les sauts sont traités comme des pauses dans ce profil historique. Aucune garantie de couverture, de calendrier de bourse ou de roulement réel.
- Comptes indépendants de 50 000 USD, budget de risque de 100 USD par opération, marges ES et MES de 10 000 et 1 000 USD par contrat. Frais aller-retour de 4 et 1 USD, glissement de sortie d'un tick. Tick de 0,25 point, soit 12,50 USD pour ES et 1,25 USD pour MES.
- Témoin sans moniteur. Deux variantes de risque à 22 USD par séance et 44 par semaine avec le verrou de drawdown à 5 % actif ou inactif. Les six variantes de coût changent isolément les frais MES (0, 2, 4 USD) ou le glissement (0, 2, 4 ticks). La dernière variante applique la politique intraminute adverse extrême. Les variantes de coûts et d'ambiguïté reprennent le témoin sans moniteur.
- La valeur projetée inclut une seule fois les frais et le glissement sur la quantité exécutée. Une réservation seule ne modifie pas cette valeur. Le prix brut sert au dénouement. Les plafonds et le risque ne garantissent pas la perte maximale. Les limites, une marge ou un budget insuffisants peuvent empêcher une entrée.

## Critères

Vérifier l'ordre des profils, les empreintes des données et des options, la fenêtre, chaque trace à l'octet près, les mesures et l'absence d'engagement final. Localiser tout écart avant de poursuivre. Le rapport Ichimoku ne fournit pas de drawdown maximal comparable à ICT. Conserver cette mesure absente. Ne pas additionner les résultats des comptes.
