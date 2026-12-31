# Diagnostic de la position simulée ESM2 — 10 juin 2022

## Portée

Cette analyse utilise des résultats historiques déjà observés et ne valide pas la stratégie. Elle examine uniquement l'état théorique du moteur avant la minute interrompue ; elle ne prouve ni un ordre réel, ni un remplissage MES, ni la priorité dans le carnet. Le témoin et ses rapports sont conservés.

Le rapport historique de dix séances indique un signal vendeur à 07:49 UTC, entrée à 4 014,75 points, stop initial 4 030,25 et cible initiale 4 002,75 ; le fill simulé est daté 07:57. Les frais étaient supposés de 1 USD aller-retour par MES et le glissement de sortie d'un tick, soit 0,25 point. Ces valeurs ne sont pas des conditions de courtage vérifiées.

## Stop théorique avant la suspension

Le script local data/audit-stop-avant-interruption-20220610.ps1 examine les 273 bougies de 07:57 à 12:29 inclus, et s'arrête avant la bougie de 12:30. Il charge également le rapport historique entier pour en extraire le signal et le fill de 07:49–07:57, et hache le CSV entier pour identifier les octets : ce travail n'est pas réalisé en aveugle, même si les calculs de prix ne lisent pas les bougies de 12:30 ou ultérieures. Rapport results/stop-avant-2022-06-10-1230-preflight-v3.json, SHA-256 `a69d2d30b54a84a37ee69e1b53dfe43e5cae0b8ae442f10b2792d5e6575dc947`. Il conserve les empreintes des données, du rapport et du code d'exit ; le code seul n'identifie pas l'environnement complet du rejeu historique.

Sur ces bougies, le plus haut est 4 024,75, inférieur au seuil théorique de proximité du stop 4 026,375. Le plus bas est 4 006,00, soit au mieux 8,75 points favorables ; la troisième extension exigerait 9,30 points après deux extensions de 1,75 point chacune. Sous le code et l'état simulés supposés, ni la règle de protection liée à la proximité ni celle exigeant quatre extensions ne peut avoir déplacé le stop : il reste théoriquement à 4 030,25 au début de la minute. Ce résultat a été relu indépendamment. La continuité effective de la position découle du rapport existant et non d'une preuve d'ordre réel.

Le rapport ne journalise pas la **cible courante** au début de 12:30. Après zéro, une ou deux extensions, elle pourrait théoriquement être 4 002,75, 4 001,00 ou 3 999,25 points. Dans l'extrait ES déjà acquis, les 485 transactions dont l'événement précède strictement l'arrêt atteignent au plus bas 4 000,25 : elles franchissent les deux premières valeurs, pas la troisième. Le franchissement de la cible initiale ne démontre donc pas une sortie de la stratégie ; la reconstitution de l'état exact doit précéder toute conclusion.

## Contournement envisagé

Un rejeu événementiel séparé pourrait utiliser les transactions ES reçues avant et après l'arrêt, sous hypothèse explicite de prix proxy MES et de remplissage simulé. Il faudrait prouver l'état courant stop/cible avant la minute, ordonner les deux flux et refuser les égalités ou désaccords d'horloge, conserver la position et ses protections pendant la pause, puis tester gaps et priorités. Le glissement adverse actuellement appliqué à toutes les sorties est une hypothèse de simulation ; il ne constitue pas la preuve du remplissage d'un ordre limite. Les données de cette seule fenêtre ne couvrent pas les autres interruptions.

## Trace bornée ultérieure

Le [protocole de trace](protocole-trace-position-20220610.md) a été figé avant ce nouveau contrôle. Le harness local a consommé exactement 6 390 bougies jusqu'à 12:29 incluse, puis arrêté le rejeu avant d'observer la bougie de 12:30. Après calcul, cinq événements et trois décisions antérieurs concordent avec le rapport historique. La trace à 12:30 indique une position simulée vendeuse d'un MES, échéance ESM2, entrée 4 014,75, stop théorique 4 030,25 et cible théorique **4 002,75** points. Le stop est avant éventuel arrondi et glissement à l'exécution. Rapport results/trace-position-pre-20220610-v1.json, SHA-256 `9a7ab1cf712aa26dd766878cdb31e369dc2d45350ae5e7a23347b44d7c3667f4` ; il conserve les hashes du code, des binaires et des entrées contrôlées avant et après le calcul.

Un rapprochement indépendant avec l'extrait ES confirme que le premier groupe à ou sous la cible a pour événement 12:30:01.086922705 et réception 12:30:01.089508687 UTC, strictement avant l'arrêt selon les deux horloges. Le plus haut des 5 368 transactions reçues dans la minute est 4 018,25, inférieur au stop théorique vendeur de 4 030,25. Plusieurs transactions partagent les mêmes horodatages ; aucun ordre entre ces transactions n'est présumé. Rapport results/audit-independant-stop-cible-esm2-20220610.json, SHA-256 `580db433ea5f1e73e2fac5b0f930f893dd24a5c8b76ae11ec84ccedcea361ad5`.

Ces observations sont compatibles avec un franchissement ES de la cible avant l'arrêt dans les données reçues. Elles ne prouvent toujours ni remplissage MES, ni priorité dans le carnet, ni disponibilité réelle, ni résultat économique vérifié. Le rejeu complet s'arrête sur la position active ; aucun ordre ou position n'est effacé.
