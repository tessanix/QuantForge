# DATA-001 — choix des historiques US

Périmètre 2022–2026 avec amorçage fin 2021, actions ordinaires, heures régulières, données disponibles au moment de la décision. Tarifs catalogue en dollars à reconfirmer avec TVA, licence, droits de stockage et accès depuis la France. Aucun fournisseur testé localement.

| Option | Intérêt | Réserve |
|---|---|---|
| [Alpaca Basic](https://docs.alpaca.markets/docs/about-market-data-api) | Premier essai gratuit. Historique depuis 2016, barres minute et cotations. Demander explicitement le flux SIP et arrêter la requête plus de 15 minutes dans le passé selon la [FAQ](https://docs.alpaca.markets/docs/market-data-faq) | Le flux gratuit en direct est limité à IEX. Vérifier le traitement des symboles historiques via [asof](https://docs.alpaca.markets/reference/stockbars) et la couverture des radiations |
| [Massive](https://massive.com/pricing) | Starter à 29 USD/mois pour cinq ans glissants et téléchargement en masse. [Référentiel daté](https://massive.com/docs/rest/stocks/tickers/all-tickers) pour les titres inactifs | Sans cotations bid/ask sur Starter. Developer à 79 USD/mois offre dix ans si la fenêtre glissante exclut la période de chauffe. Advanced à 199 USD dépasse le budget |
| [Databento](https://databento.com/pricing) | Vérification ciblée de séances ambiguës, coût à estimer au volume. [Security Master](https://databento.com/docs/datasets/security-master) à chiffrer séparément | Le [carnet Nasdaq](https://databento.com/docs/datasets/xnas-itch) ne représente pas seul les meilleures cotations consolidées |

## Décision proposée
Tester Alpaca avant toute dépense. Comparer les volumes de 9 h 30 à 9 h 35 avec une seconde source, en contrôlant la convention de timestamp, les enchères, les splits et les bougies absentes. Inclure un renommage, une radiation et une séance écourtée. Mesurer couverture, coût, cadence et reproductibilité. Ne pas valider une étude sur les seuls survivants. Ne pas extrapoler une simulation SIP au direct IEX sans mesurer l’écart.

## Préparer un échantillon de données minute

La commande suivante lit deux variables d’environnement locales ALPACA_API_KEY et ALPACA_API_SECRET. Elle interroge uniquement l’API de données et écrit les barres brutes sur la sortie standard. Utiliser un compte autorisé, sans partager les secrets. Le dossier data est ignoré par Git.

    if (Test-Path data/aapl-sample.json) { throw "Choisir un fichier de sortie libre." }
    New-Item -ItemType Directory -Force data | Out-Null
    dotnet run --project src/QuantForge.Console -- fetch-bars AAPL 2022-01-03T14:30:00Z 2022-01-03T14:35:00Z > data/aapl-sample.json

Le début est inclus et la fin exclue. La requête utilise SIP, les prix bruts et asof=-. Elle suit les pages et demande des horaires avec décalage explicite. La sortie n’est pas automatiquement contrôlée par HistoricalMinuteBarValidator. Les barres finales n’établissent pas leur disponibilité en temps réel. Consulter [le protocole Alpaca](../protocoles/donnees/protocole-alpaca.md) avant toute utilisation pour un backtest.
