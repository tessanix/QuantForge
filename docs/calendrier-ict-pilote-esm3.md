# Calendrier hypothétique du diagnostic ICT ESM3

## Statut et bornes

Le fichier [ict-esm3-pilot-sessions.json](../configs/ict-esm3-pilot-sessions.json) décrit **quatorze séances candidates** d’un seul contrat ESM3, retenues avant lecture de résultat ICT pour ce bloc sur la base des audits locaux de couverture. Ce calendrier rétrospectif est une hypothèse de diagnostic, pas un calendrier CME attesté ni une preuve de connaissance préalable. Les années 2021–2023 ont déjà été utilisées en recherche ; aucune validation indépendante n’est revendiquée.

| Rôle prévu | Première ouverture UTC | Dernière clôture UTC | Dates de transaction supposées |
| --- | --- | --- | --- |
| Amorçage | 19 mars 2023 22 h | 24 mars 2023 21 h | 20–24 mars |
| Pilote, semaine complète | 26 mars 2023 22 h | 31 mars 2023 21 h | 27–31 mars |
| Pilote, semaine partielle | 2 avril 2023 22 h | 6 avril 2023 21 h | 3–6 avril |

Chaque séance supposée s’étend de 22 h UTC à 21 h UTC le lendemain, soit 18 h–17 h à New York sur ces dates. Les bornes de début sont inclusives, les bornes de fin exclusives. La semaine finale se termine volontairement avant la séance réduite du 7 avril et est **partielle** : sa dernière ligne porte `endsWeek=false`. Elle ne doit pas être présentée comme une semaine complète ou servir de semaine précédente à une décision ultérieure. La dernière semaine précédente utilisable pour les séances du 3 au 6 avril est celle du 27 au 31 mars, sous réserve des vérifications du flux. Aucun roulement ni mélange des données ESH3 et ESM3 n’est autorisé ; le compte et les indicateurs sont initialisés séparément.

Les dates de transaction sont des étiquettes supposées : les statuts ne les attestent pas. `scheduleKnownAtUtc=2023-03-19T21:59:00Z` est une valeur hypothétique et contrefactuelle permettant de représenter un calendrier supposé connu avant la première séance ; ce n’est ni une date de publication ni une heure de réception fournisseur. Utiliser uniquement `IctCalendarBasis.Hypothetical`, jamais `Attested`. La disponibilité des bougies à la clôture reste supposée, non vérifiée.

## Vérifications locales et limites

Les quatorze paires ouverture/clôture concordent avec les séances candidates ESM3 dans `data/cme-sessions-status-candidate.json` ; toutes déclarent zéro pause interne. Aucun des 56 instants ESM3 recensés comme minutes pleinement manquantes dans `results/cme-status-candidate-coverage-v2.json` ne tombe dans ces quatorze intervalles. Aucun chevauchement de frontière ESM3 n’est recensé dans `results/boundary-audit-61-detail.json`. Ces audits sont rétrospectifs : ils ne démontrent ni origine authentifiée, ni couverture exhaustive, ni droits, ni absence de messages tardifs. Le précontrôle de statut et la validation effective de toutes les minutes restent obligatoires avant tout rejeu.

Les lacunes recensées commencent dès le 6 avril 2023 à 22 h 30 UTC, après la dernière borne retenue, pendant la séance du 7 avril : elles ne sont ni comblées ni interprétées automatiquement comme une fermeture. L’absence de bougie peut signifier absence de transaction ou donnée manquante. Les statuts d’ouverture peuvent être reçus après leur instant événement ; les OHLC minute ne prouvent ni ordre intraminute ni remplissage MES. Le futur rejeu doit refuser tout statut, engagement ou ambiguïté non pris en charge, sans effacer une position.

La commande ICT actuelle est encore spécialisée ESH3 et instrument 206299 : une adaptation explicite doit vérifier ESM3/instrument 95414 et leur manifeste de statut, sans affaiblir les contrôles ni mélanger les échéances. Les neuf séances prévues après amorçage forment un échantillon de diagnostic trop court pour conclure à une rentabilité ou à un effet robuste du verrou de drawdown. Les conditions de financement, frais, marge et calendrier doivent être fixées dans un protocole propre avant toute simulation.

## Identités locales

| Fichier | SHA-256 |
| --- | --- |
| `configs/ict-esm3-pilot-sessions.json` | `4739280874CA6584A333477203F0211BE7318C0ED663263F3A3F2F2D6C203ED5` |
| `data/cme-sessions-status-candidate.json` | `C479C077438C77852E5F8EE7067BDC561494E70657F903FEC2EBAEF0951C151B` |
| `results/cme-status-candidate-coverage-v2.json` | `3D4709E06063D40BAB9472F3E3B8709E3CE565329D2FACBC7B2B3D6ADF94E75C` |
| `results/boundary-audit-61-detail.json` | `326ECDF333C29C563ABEF8335414B1197A8E61C9C6A3C9E217609B767AFB3EC3` |
| `data/databento-status-2021-2023/ESM3.csv` | `4C35976392DB5AD0F262433C07C51C867794ABAD1AD08C2B42917FAEB56E397C` |
| `data/databento-status-evidence-v1.json` | `F4C2E5B3B62755EFFAA5219C07A6D8569A95524B03C23F6DFF0F84012281D797` |
| `data/normalise/databento/GLBX.MDP3/ESM3/manifest.json` | `56ED8FB938B49C6AC217EBAAB63F6070F02871E701098CB9ABA1DB2199C01FE1` |
| `data/normalise/databento/GLBX.MDP3/ESM3/ohlcv-1m.csv` | `B6BFAFAA7FC2413CD3576B0DBB905B80F4A3D121E3B5FB3ACDC7B46D2E7D3D06` |

Les empreintes montrent une cohérence locale, sans prouver authenticité ni droits. Données et rapports volumineux restent locaux et exclus de Git. Aucun backtest ICT sur ESM3 n’a été lancé au titre de cette préparation.