# TradingBot

Application console de recherche ORB en .NET 10 et C# 14. Aucun accès courtier ni ordre réel. Backtest multi-séances disponible sur historique synthétique.

[Pilotage](docs/pilotage.md) · [Sprint 1](docs/sprint-01.md) · [Instructions des agents](AGENTS.md)

## Démarrage

Depuis la racine du dépôt avec le SDK 10 de préférence (global.json autorise un SDK supérieur en repli, runtime 10 requis), exécuter

```powershell
dotnet build TradingBot.slnx
dotnet test TradingBot.slnx
dotnet run --project src/TradingBot.Console -- validate configs/orb-v1.json
dotnet run --project src/TradingBot.Console -- size configs/orb-v1.json configs/sizing-example.json
```

Le code retour vaut 0 en cas de succès, 1 pour un fichier invalide ou inaccessible et 2 pour une commande incorrecte. Les paramètres JSON couvrent une partie du [protocole ORB](docs/comparaison-orb.md).

## Dimensionnement simulé

Le scénario fictif donne 5 actions de 100 USD, stop théorique à 99,70 USD, frais estimés à 0,90 USD et risque prévu de 2,40 USD. Le résultat zéro action signifie que le budget ne permet aucune entrée.

Les montants sont en decimal. Le taux usdPerEur indique le nombre de dollars par euro. Le cash disponible exclut les réservations. Le risque engagé inclut les ordres en attente. Le calcul réserve les coûts aller-retour en totalité et arrondit la quantité à l'entier inférieur sous les trois plafonds de montant, de cash et de risque. Les coûts sont hypothétiques et combinent un montant fixe et des points de base du nominal. Le scénario doit préciser tickSizeUsd. Le stop vendeur est arrondi vers le bas avant dimensionnement. Le modèle ne simule ni tarification complète ni saut de prix. Le stop ne garantit aucune perte maximale.

## Architecture

Directory.Build.props centralise la cible et la version du langage. Le cœur ne dépend ni de LEAN ni de la console. La console assure la lecture JSON stricte et la présentation des résultats. Les tests xUnit vérifient en particulier les limites de budget et les refus.

La sonde tests/LeanProbe cible également net10.0 et reste hors solution. Elle teste le chargement du type QCAlgorithm et une moyenne mobile de deux valeurs. Avant toute intégration, réexaminer les alertes sur [DotNetZip 1.16.0](https://github.com/advisories/GHSA-xhg6-9j5j-w4vf) et [System.Drawing.Common 4.7.0](https://github.com/advisories/GHSA-rxg9-xrhp-64gj) de la version QuantConnect.Algorithm 2.5.17554.


## Rejouer une séance fictive

Depuis la racine du dépôt en PowerShell

```powershell
dotnet run --project src/TradingBot.Console -- simulate configs/orb-v1.json configs/session-demo.json
```

Le JSON renvoyé contient les événements UTC, les transactions closes et le rapprochement du compte en USD. Le scénario du 10 mars 2026 utilise 2 200 USD, équivalent fictif de 2 000 EUR au taux de 1,10. Résultat de contrôle : deux opérations, +5,70 USD net et risque final nul. Aucun rendement ne peut en être déduit.

Le scénario fournit une bougie initiale par symbole et des statistiques historiques précalculées. rangeMinutes et historySessions doivent coïncider avec la configuration. Les bougies retardées sont exclues au classement, les égalités départagées par symbole. Une tentative par titre, au premier prix observé au moins un pas au-dessus du haut. Les prix après ouverture sont ordonnés par secondsFromOpen puis par ordre du fichier. La fenêtre de 55 minutes exclut sa borne finale. La liquidation requiert un prix dans les cinq dernières minutes avant la clôture. Sans prix le scénario échoue.

Ce rejeu local sur événements synthétiques suppose une exécution intégrale au prix observé avec coûts aller-retour réservés à l’entrée. Les produits des ventes restent indisponibles. Le calendrier hors week-end, les jours fériés et les séances écourtées sont à renseigner dans les scénarios. Aucun flux réel, courtier ou moteur LEAN ne participe à ce test.

## Backtest synthétique multi-séances

```powershell
dotnet run --project src/TradingBot.Console -- backtest configs/orb-v1.json configs/backtest-demo.json configs/history-demo.csv
```

[Format et limites](docs/historique-synthetique.md). Cette commande écrit le rapport JSON sur la sortie standard. Le dossier results est ignoré par Git. Utiliser une redirection pour conserver un nouveau rapport.
## Architecture de la vague 4

- TradingBot.Core porte les règles, les indicateurs et les contrôles de risque.
- TradingBot.Infrastructure traduit le CSV de démonstration et fournit ses horaires.
- TradingBot.Backtesting orchestre les séances, le courtier simulé et les rapports.
- TradingBot.Console relie les composants. La [sonde LEAN](docs/lean-proof.md) reste indépendante.
