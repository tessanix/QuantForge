# Vague 7 — cache mensuel des actions US

Dans PowerShell 7.1 ou ultérieur, à la racine de QuantForge, lancer une seule instance du script.

```powershell
pwsh -File .\Fetch-2023.ps1
```

Saisir les deux clés Paper aux invites masquées. Elles restent dans l’environnement du processus le temps de l’acquisition et sont restaurées en sortie. Le script appelle uniquement la commande de données `fetch-bars`. Vérifier les droits de conservation de l’historique avant de télécharger. Voir [le protocole](protocole-alpaca.md).

Les 120 lots couvrent les douze mois de 2023 pour AAPL, MSFT, AMZN, GOOGL, META, NVDA, AMD, INTC, CSCO et QCOM. Le script reprend le fichier pilote AAPL de mars si présent et vérifiable. Les bornes mensuelles partent de minuit à New York et sont converties en UTC en tenant compte des changements d’heure. Le début est inclus, la fin exclue. Les prix et volumes sont bruts, en dollars américains et en titres. Les bougies SIP d’une minute incluent les horaires étendus. La CLI désactive le remappage des symboles.

## Reprise et contrôle

Chaque tableau JSON contient une bougie par ligne. Le manifeste voisin conserve la date de récupération, le symbole, les bornes, le flux, l’ajustement, la résolution et l’empreinte SHA-256. Exemple de paire locale hors Git dans `data/2023` avec `MSFT-202311.json` et `MSFT-202311.json.meta.json`.

Relancer la même commande après une coupure ou une limitation du fournisseur. Les lots terminés sont contrôlés puis ignorés. Un lot inachevé reprend au début du mois. La publication des fichiers temporaires `.part` intervient après vérification. Si les métadonnées ou l’empreinte divergent, le script s’arrête. Pour retélécharger ce lot, mettre sa paire de fichiers de côté hors du cache avant de relancer. La vérification du cache ne garantit ni la couverture des séances ni la qualité des prix. Le moteur de rejeu effectue ses contrôles séparément.

```powershell
# Vérifier l’année entière sans télécharger
pwsh -File .\Fetch-2023.ps1 -Offline

# Dans une session PowerShell, sélectionner quelques lots
.\Fetch-2023.ps1 -Symbols AAPL,MSFT -Months 3,11
```

## Décision de stockage

Le pilote AAPL d’environ 1,55 Mo donne un ordre de grandeur de 186 Mo pour 120 lots similaires. La taille réelle dépend des symboles et des séances. Le découpage mensuel permet de traiter un lot à la fois avec les lecteurs JSON existants. Pour ce pilote, conservons la lisibilité et le contrôle par fichier.

Parquet permettrait à un lecteur compatible de lire seulement certaines colonnes et de compresser les séries. Ce rejeu utilise tous les champs OHLCV et les horodatages. Avant d’ajouter une dépendance, mesurer sur le même historique la taille, le temps de lecture et la mémoire maximale. Vérifier également l’identité des prix décimaux, volumes entiers, dates UTC et rapports. Aucun gain Parquet n’a été mesuré à ce stade.
