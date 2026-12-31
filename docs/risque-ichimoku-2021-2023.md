# Limites de risque du rejeu Ichimoku exploratoire

## Fonctionnement

Les options facultatives riskLimits définissent dailyLossUsd et weeklyLossUsd en USD et drawdownFraction en fraction du sommet. Les valeurs sont strictement positives, le drawdown au plus égal à 1. Une égalité au seuil déclenche le verrou. Les seuils de perte sont évalués depuis la valeur du compte au début de la journée ou semaine, et incluent gains et pertes réalisés et latents. Le drawdown suit le plus haut constaté et reste verrouillé pendant le rejeu.

Chaque minute est traitée uniquement après réception. Après les exécutions, la valeur au dernier cours de clôture inclut les frais aller-retour et le glissement de sortie projetés pour une position ouverte. Après clôture, le solde net évite de déduire deux fois les coûts. Un ordre en attente est annulé à la suspension. Les sorties de protection restent possibles. Le verrou manuel est séparé du verrou journalier ou hebdomadaire ; la levée de ce dernier ne réactive pas une suspension manuelle.

La date de risque est provisoirement la date UTC de la liquidation fournie. Cela suit le regroupement exploratoire à 22 h UTC, sans constituer un calendrier futures vérifié. Au début d’une nouvelle séance, la référence est la dernière valeur connue avant traitement de la minute reçue. Le journal riskEvents contient les changements de raison, leur date, la valeur, le sommet et l’éventuelle annulation d’ordre. riskSessions conserve pour chaque séance la dernière clôture reçue et la valorisation correspondante. Une valeur null dans riskEvents signifie que le blocage de risque est levé.

La surveillance aux clôtures de minute peut manquer une perte ou un sommet intraminute et ne voit pas les prix dans les lacunes. Une suspension constatée à réception ne peut annuler rétroactivement une entrée déjà exécutée dans cette minute. Un stop, une limite de perte ou une marge prévue ne garantissent pas de perte maximale en cas de gap. Le MES reste ici simulé aux prix ES, avec échéance et ajustement inconnus.

## Comparaison exploratoire

Le témoin sans limites supplémentaires est inchangé : 1 058 transactions et +5 223,25 USD nets. Un second rejeu utilise les mêmes données et conventions et ajoute les limites illustratives de configs/ichimoku-risk-study.json : 22 USD par jour et 44 USD par semaine, correspondant à 20 et 40 EUR avec un taux fixe hypothétique de 1,10 USD/EUR, et un drawdown de 5 %. Ces seuils proviennent du protocole de recherche ; ils ne sont pas un conseil ni un barème de courtier. Le budget de risque prévu par opération reste à 100 USD et le capital simulé à 50 000 USD. Une seule opération peut donc dépasser le seuil journalier avant la prochaine observation, et ces paramètres ne représentent pas un compte de 2 000 EUR.

| Mesure | Témoin | Limites illustratives |
|---|---:|---:|
| Transactions closes | 1 058 | 439 |
| Résultat net USD | +5 223,25 | +1 398,50 |
| Capital final USD | 55 223,25 | 51 398,50 |
| Profit factor net | 1,183 | 1,128 |
| Drawdown réalisé après clôtures | 2,577 % | 2,297 % |
| Minutes ambiguës | 63 | 19 |

Le second rapport contient 1 224 signaux refusés pour suspension et 353 transitions vers un motif de risque : 245 vers la limite journalière et 108 vers la limite hebdomadaire. Ce sont des événements et non des journées ou semaines distinctes. Aucun événement de drawdown à 5 % et aucune annulation d’ordre en attente n’ont été observés dans ce rejeu. La première suspension est enregistrée le 5 janvier 2021 à 18 h 18 UTC, valeur 49 975,25 USD, motif DailyLossLimit. Les transactions closes sont au nombre de 151, 128 et 160 pour les années de sortie 2021, 2022 et 2023 ; leurs résultats nets respectifs sont +202,75, +1 412,00 et −216,25 USD. Une même perte pouvant traverser un seuil et un stop entre deux observations, les seuils ne bornent pas les pertes.

Les données, leurs 1 282 interruptions, l’échéance inconnue, l’absence de frais de roulement et la convention d’ambiguïté demeurent celles du témoin décrit dans sensibilite-ichimoku-2021-2023.md. Le rapprochement du témoin relancé sans limites retrouve exactement ses transactions, son solde et ses 63 minutes ambiguës. Aucune conclusion prospective, aucune donnée 2026 et aucun compte réel.

Les rapports locaux results/ichimoku-risk-temoin-2021-2023.json et results/ichimoku-risk-2021-2023.json, ainsi que results/ichimoku-risk-2021-2023.manifest.json, sont ignorés par Git. Le manifeste conserve les empreintes des données, configurations, rapports et binaires utilisés. La commande de rejeu est dotnet run --no-build --project src/QuantForge.Console -- ichimoku-csv-observed configs/ichimoku-risk-study.json data/ES-2021-2023.csv.
