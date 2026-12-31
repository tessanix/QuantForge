# Calendrier hypothétique du pilote ICT ESH3

## Statut

Le fichier [ict-esh3-pilot-sessions.json](../configs/ict-esh3-pilot-sessions.json) matérialise les dix séances du [protocole ICT](protocole-ict-causal-v1.md), choisi avant lecture de résultats ICT. Ce calendrier est une **hypothèse rétrospective**, pas un calendrier CME attesté ni une preuve que ses horaires étaient connus à l’époque. La sélection des semaines repose sur les audits de qualité préexistants, et non sur les performances de la stratégie. Aucun backtest ICT n’a été effectué dans cette préparation.

## Bornes et construction

Pour chaque semaine, cinq séances successives sont supposées de 23 h UTC à 22 h UTC le lendemain, soit 18 h à 17 h à New York sur ces dates. Les ouvertures ont lieu du dimanche au jeudi inclus ; la fermeture hebdomadaire court du vendredi 22 h UTC au dimanche suivant 23 h UTC. Les bornes sont inclusives à l’ouverture et exclusives à la fermeture ; aucune bougie ne doit être fabriquée dans les pauses.

| Rôle | Première ouverture UTC | Dernière clôture UTC | Dates de transaction supposées |
| --- | --- | --- | --- |
| Amorçage | 2023-01-29 23:00 | 2023-02-03 22:00 | 30 janvier – 3 février |
| Pilote | 2023-02-05 23:00 | 2023-02-10 22:00 | 6 – 10 février |

Le calendrier contient une ligne par séance, aucune pause interne déclarée et les drapeaux `startsWeek` / `endsWeek` sur les première et dernière séances de chaque semaine. La date de transaction est une **étiquette supposée** égale à la date locale New York suivant l’ouverture de 18 h ; elle ne provient pas des statuts, dont la date de transaction est indiquée non vérifiée. Le choix sert aux limites journalières et hebdomadaires de la simulation, sans établir la date CME réelle.

Chaque ligne porte `scheduleKnownAtUtc=2023-01-29T22:59:00Z`, valeur **hypothétique et contrefactuelle** choisie pour représenter la disponibilité du calendrier avant la première séance. Elle ne provient pas du fournisseur et ne prouve en rien la publication ou la réception du calendrier à cette date. Tout appel à `IctContextAggregator` doit explicitement utiliser `IctCalendarBasis.Hypothetical`, jamais `Attested`.

## Contrôles effectués et limites

Les dix ouvertures et clôtures ont été rapprochées une par une de `data/cme-sessions-status-candidate.json`, pour ESH3 et son identifiant fournisseur. Chaque séance candidate correspondante indique zéro pause interne. Le rapport `results/cme-status-candidate-coverage-v2.json` ne liste aucune minute manquante pour ESH3 dans les dix intervalles ; `results/boundary-audit-61-detail.json` ne recense aucune bougie de frontière dans ces intervalles. Ces contrôles utilisent des audits locaux rétrospectifs : ils ne démontrent ni la complétude, ni la provenance authentifiée, ni les droits, ni l’absence de tous les événements tardifs. Le rejeu doit à nouveau vérifier les octets et sa couverture effective.

Les statuts d’ouverture peuvent être reçus après leur instant événement ; les actions 6 et 7 peuvent partager un même `ts_event`. Le calendrier supposé ne prouve donc pas qu’un prix de première ouverture était exécutable après réception du statut. La disponibilité des barres à leur clôture est une hypothèse non vérifiée, distincte de `ts_recv` fournisseur. Les OHLC minute ne déterminent pas l’ordre intraminute des touches ou le remplissage MES. Il faut refuser les statuts ou engagements non gérés et tracer l’arrêt, sans interpoler ni effacer une position.

La partition est celle du seul contrat brut ESH3 ; aucune opération de roulement ni mélange d’échéances n’est prévu. La première semaine est réservée à l’amorçage ; les cinq séances suivantes forment un échantillon de diagnostic insuffisant pour mesurer une rentabilité récurrente ou des différences robustes de drawdown. Les fenêtres horaires ICT et la liquidation expérimentale à 16 h 45 New York sont celles du protocole, pas celles des fichiers de séances Ichimoku.

## Identités locales

SHA-256 contrôlés après génération, sans modification des sources :

| Fichier | SHA-256 |
| --- | --- |
| `configs/ict-esh3-pilot-sessions.json` | `3EEEF26CA093AB035C3FE1B87F3FCF5B8E0F18B193AA9ACCFC01D01447E16913` |
| `docs/protocole-ict-causal-v1.md` | `3A7087106980F7723A1F8A05E315325915DA7B3A0BE95FDCED9A0B529DBCE80A` |
| `data/cme-sessions-status-candidate.json` | `C479C077438C77852E5F8EE7067BDC561494E70657F903FEC2EBAEF0951C151B` |
| `results/cme-status-candidate-coverage-v2.json` | `3D4709E06063D40BAB9472F3E3B8709E3CE565329D2FACBC7B2B3D6ADF94E75C` |
| `results/boundary-audit-61-detail.json` | `326ECDF333C29C563ABEF8335414B1197A8E61C9C6A3C9E217609B767AFB3EC3` |
| `data/databento-status-2021-2023/ESH3.csv` | `BE593C062F4A4FEBA124A942AE60B499230B85113B59CC7B5BB5832D8FC06D77` |
| `data/normalise/databento/GLBX.MDP3/ESH3/manifest.json` | `91578FD21B3B9852E68C8B1787E6B50695530EEFDE369F590B769D60F57AC59A` |
| `data/normalise/databento/GLBX.MDP3/ESH3/ohlcv-1m.csv` | `BB9459D28A1FEC5FB8BCB7A4577BA6E4B01D5F94C5125443B924984AB0E46D35` |

Le fichier de calendrier est versionnable ; les données et rapports volumineux restent locaux et exclus de Git. Les empreintes prouvent une identité locale, pas une authenticité fournisseur ou les droits associés.
