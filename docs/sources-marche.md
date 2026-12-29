# DATA-001 — choix des historiques US

Périmètre 2022–2026 avec amorçage fin 2021, actions ordinaires, heures régulières, données disponibles au moment de la décision. Tarifs catalogue en dollars à reconfirmer avec TVA, licence, droits de stockage et accès depuis la France. Aucun fournisseur testé localement.

| Option | Intérêt | Réserve |
|---|---|---|
| [Alpaca Basic](https://docs.alpaca.markets/docs/about-market-data-api) | Premier essai gratuit. Historique depuis 2016, barres minute et cotations. Demander explicitement le flux SIP et arrêter la requête plus de 15 minutes dans le passé selon la [FAQ](https://docs.alpaca.markets/docs/market-data-faq) | Le flux gratuit en direct est limité à IEX. Vérifier le traitement des symboles historiques via [asof](https://docs.alpaca.markets/reference/stockbars) et la couverture des radiations |
| [Massive](https://massive.com/pricing) | Starter à 29 USD/mois pour cinq ans glissants et téléchargement en masse. [Référentiel daté](https://massive.com/docs/rest/stocks/tickers/all-tickers) pour les titres inactifs | Sans cotations bid/ask sur Starter. Developer à 79 USD/mois offre dix ans si la fenêtre glissante exclut la période de chauffe. Advanced à 199 USD dépasse le budget |
| [Databento](https://databento.com/pricing) | Vérification ciblée de séances ambiguës, coût à estimer au volume. [Security Master](https://databento.com/docs/datasets/security-master) à chiffrer séparément | Le [carnet Nasdaq](https://databento.com/docs/datasets/xnas-itch) ne représente pas seul les meilleures cotations consolidées |

## Décision proposée
Tester Alpaca avant toute dépense. Comparer les volumes de 9 h 30 à 9 h 35 avec une seconde source, en contrôlant la convention de timestamp, les enchères, les splits et les bougies absentes. Inclure un renommage, une radiation et une séance écourtée. Mesurer couverture, coût, cadence et reproductibilité. Ne pas valider une étude sur les seuls survivants. Ne pas extrapoler une simulation SIP au direct IEX sans mesurer l’écart.
