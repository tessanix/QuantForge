# Vague 9 — horaires, activité et préouverture

Depuis la racine du dépôt, ces commandes relisent les 120 lots locaux et produisent results/hours-2023.json. Le programme autonome réutilise le calendrier et les contrôles du cache du moteur.

    dotnet test integrations/HoursStudy/Tests
    dotnet run --project integrations/HoursStudy

## Méthode

Les dix titres de configs/universe-2023.json couvrent 248 journées complètes en 2023. Les deux séances écourtées sont exclues des comparaisons mais leur dernier cours de séance sert de référence le lendemain. Dix-huit intervalles de trente minutes vont de 8 h à 17 h à New York, début inclus et fin exclue. Chaque intervalle dispose de 2 480 observations titre-jour. Les changements d’heure suivent SessionClock.

La couverture correspond à la part des minutes représentées par une bougie disponible à la fin de l’intervalle. La colonne « complets » exige trente bougies distinctes. En séance régulière, toute lacune interrompt le calcul. Hors séance, les lacunes sont conservées sans interpolation. On ignore si elles proviennent de l’absence de transactions admissibles ou de données manquantes.

Le volume est la somme des actions observées dans chaque fenêtre, nulle si la fenêtre est vide. L’amplitude est la différence entre le haut et le bas observés, divisée par le premier prix d’ouverture disponible puis multipliée par 10 000. Les fenêtres vides sont exclues du calcul d’amplitude. Les médianes pondèrent chaque titre-jour de la même façon. La part de la première minute est rapportée au volume observé de la fenêtre lorsqu’il est positif.

## Résultats choisis

| Heure de début | Couverture | Complets | Volume médian observé | Amplitude médiane en pb |
|---|---:|---:|---:|---:|
| 08 h 00 | 69,66 % | 428 | 79 392 | 76,08 |
| 09 h 00 | 78,73 % | 837 | 105 157,5 | 52,07 |
| 09 h 30 | 100 % | 2 480 | 4 784 754,5 | 124,00 |
| 10 h 00 | 100 % | 2 480 | 2 860 506,5 | 81,89 |
| 12 h 30 | 100 % | 2 480 | 1 356 156,5 | 41,49 |
| 15 h 30 | 100 % | 2 480 | 3 775 640 | 50,29 |
| 16 h 00 | 74,88 % | 438 | 4 719 091,5 | 24,84 |
| 16 h 30 | 58,60 % | 194 | 42 390 | 15,87 |

La première minute de 16 h concentre en médiane 92,07 % du volume observé jusqu’à 16 h 30. La différence avec la demi-heure suivante invite à isoler cette minute avant d’étudier la liquidité après clôture. Les volumes ne permettent pas d’établir le spread, la profondeur du carnet ou le prix exécutable. Aucun ordre hors séance n’est simulé.

## Instantané à 9 h 30

Chaque élément de premarket décrit les seules observations de 9 h à 9 h 30. changeBps compare la dernière clôture de minute de 9 h 29 au dernier cours minute de séance régulière de la veille. L’indicateur est disponible dans 2 279 cas sur 2 480 et reste nul au sens JSON si l’un des deux cours manque. La première transaction de 9 h 30 ne participe jamais au calcul. Les valeurs sont brutes et les bougies supposées disponibles à leur fin, sans historique des corrections ou de la latence. Les séances incomplètement couvertes peuvent sous-estimer l’amplitude et le volume. Ces indicateurs exploratoires ne conditionnent aucune entrée du moteur.

Trois tests vérifient les bornes, le retard, l’absence du dernier cours et les doublons. Les comparaisons sont descriptives, sans estimation de performance ni coût de transaction.
