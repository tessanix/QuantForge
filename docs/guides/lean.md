# Vérifications synthétiques avec LEAN

Ces deux sondes isolées vérifient l’heure de liquidation et le prix après franchissement d’un stop. Elles ne couvrent pas la sélection des titres ni les conditions d’exécution réelles.

[Témoin local de la vague 4](#témoin-local-de-la-vague-4) · [Comparaison d'un stop franchi par un saut de prix](#comparaison-dun-stop-franchi-par-un-saut-de-prix)

## Témoin local de la vague 4

Lancer depuis la racine du dépôt sous PowerShell avec le SDK .NET 10.

```powershell
./integrations/LeanProof/Run.ps1
```

Le projet isolé appelle directement Engine.Run de QuantConnect.Lean.Engine, Queues et Messaging 2.5.18356 sans CLI, Docker, courtier ou compte cloud. NuGet restaure les packages et le script télécharge au premier lancement deux fichiers de référence du [dépôt LEAN](https://github.com/QuantConnect/Lean/tree/master/Data). Leur SHA-256 est contrôlé, toute nouvelle révision exige une revue. La simulation ne nécessite aucun flux de données externe. Les fichiers générés restent dans integrations/LeanProof/bin/demo.

### Contrôle effectué

390 bougies minute fictives XYZ le 10 mars 2026. La première plage de cinq minutes atteint 99,80 USD. La clôture de la minute suivante déclenche un achat au marché de cinq actions à 100 USD à 9 h 36 heure de New York. Vente à 15 h 55 à 100 USD. Les fichiers OrbDemo-order-events.json et OrbDemo-summary.json confirment deux ordres, 0 USD brut, 2 USD de frais et 2 198 USD finaux sur 2 200 USD. Résultat reproduit et code retour 0. Le script contrôle le nombre d’ordres et le capital final.

### Limites et décision

Le témoin vérifie la faisabilité technique. La quantité est fixe, sans RVOL, stop, réservation de risque ou glissement. Les exécutions s’appuient sur les TradeBar faute de cotations, ce que LEAN signale. Le moteur journalise aussi une erreur avec repli fonctionnel sur le fichier historique market-hours-database.json, dont le support doit disparaître. Migrer avant toute mise à jour. Aucun rapprochement financier avec le backtest multi-séances ne doit être déduit de cette démonstration.

Conserver cette intégration hors solution principale. La restauration NuGet a notamment signalé DotNetZip 1.16.0, System.Drawing.Common 4.7.0, System.Net.Http.WinHttpHandler 4.4.0, System.Private.ServiceModel 4.4.0 et System.ServiceModel.Primitives 4.4.0. Auditer et traiter ces dépendances avant extension. Ne pas importer d’archives tierces dans la sonde. Pour étendre la comparaison, aligner données, ordres, calendrier et coûts, puis vérifier chaque événement.

### Comparaison à heure alignée

La première sonde liquidait à 15 h 56, ce qui donnait 2 208 USD. Le premier cours à 102 USD est précisément la clôture de minute reçue à 15 h 56. À 15 h 55 le prix est encore 100 USD. En alignant LEAN sur la règle du projet, les deux moteurs terminent à 2 198 USD. Le test EngineBoundaryTests reproduit le même parcours de prix après la première bougie et fixe les coûts à 2 USD. Ce contrôle ne compare ni la sélection des actions ni le réalisme des exécutions.

## Comparaison d'un stop franchi par un saut de prix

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
