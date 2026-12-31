# ICT ESH3 — risque assoupli à capital constant

## Résultat des deux scénarios

Les deux rejeux appliquent le [protocole figé](protocole-ict-risque-assoupli-v1.md) à un capital fictif de 2 200 USD, sur les mêmes dix séances ESH3 : cinq pour l’amorçage, du 29 janvier au 3 février 2023, et cinq de pilote, du 6 au 10 février 2023. Ils diffèrent uniquement par l’activation du verrou persistant de drawdown. Les plafonds journaliers et hebdomadaires restent actifs dans les deux cas.

| Mesure | Drawdown activé | Drawdown désactivé |
| --- | ---: | ---: |
| Capital initial / final | 2 200 / 2 206,50 USD | 2 200 / 2 206,50 USD |
| Propositions de signal | 64 | 64 |
| Refus pour budget insuffisant | 63 | 63 |
| Transactions closes | 1 | 1 |
| Résultat net simulé | +6,50 USD | +6,50 USD |
| Drawdown maximal observé | 52,50 USD ; 2,33 % | 52,50 USD ; 2,33 % |
| Suspensions de risque | 0 | 0 |
| Positions, ordres et risque réservés à la fin | Aucun | Aucun |

Les rapports complets sont identiques octet pour octet. Les dix événements de risque correspondent aux débuts de séance et ne comportent aucun motif de suspension. **Le verrou ne s’est pas déclenché : ce pilote ne mesure donc toujours pas son effet.** Les maximums de drawdown en montant et en fraction sont calculés séparément ; ils décrivent la valeur observée aux ouvertures, sorties et clôtures M1, pas tous les creux intraminute.

## Transaction et rapprochement

Le 6 février 2023, un signal vendeur est décidé à 19 h 35 UTC, puis un MES est simulé à 19 h 36 UTC au prix ES de 4 124,50 points. La distance initiale au stop est de 9,25 points et l’objectif de 27,75 points, soit 3R. La réservation estime le risque à 48,50 USD et la marge à 1 000 USD. La position est liquidée à 21 h 45 UTC, selon la convention du pilote : le premier prix ES observé est 4 122,75 points, puis un tick de glissement défavorable conduit à 4 123,00 points dans le rapport.

Le rapprochement de la vente d’un MES est le suivant : (4 124,50 − 4 122,75) × 5 = **+8,75 USD bruts** ; moins 1,25 USD de glissement à la sortie et 1 USD de frais aller-retour donne **+6,50 USD nets**. Les deux ouvertures ES indiquées correspondent aux bougies normalisées locales. Elles ne prouvent pas qu’un MES aurait pu être exécuté à ces prix.

La transaction explique le passage du solde à 2 206,50 USD au 6 février ; il reste inchangé pendant les quatre autres séances pilotes. Les 63 refus sont tous motivés par `InsufficientRiskBudget`. Un refus ne consomme pas la fenêtre et plusieurs propositions rapprochées peuvent concerner un même contexte de marché. Les 64 propositions ne constituent donc pas autant de transactions indépendantes. Par rapport au [témoin initial](resultats-ict-pilote-esh3.md), le budget plus élevé modifie aussi les occasions ultérieures : les 74 propositions du témoin ne sont pas un panier fixe à rejouer.

## Hypothèses et portée

Le budget théorique fixe est passé de 22 à 55 USD par opération, soit 2,5 % du capital initial ; les limites de perte par séance et par semaine passent de 22/44 à 110/220 USD. Le seuil de drawdown reste à 5 %. Les marges et coûts supposés sont inchangés : 1 000 USD de marge MES, 1 USD de frais aller-retour et un tick de glissement de sortie de 1,25 USD. Ces seuils, choisis après avoir observé les refus du premier pilote, sont élevés pour le capital retenu et ne constituent pas une recommandation pour un compte réel. Un gap ou un remplissage imparfait peut dépasser le risque réservé et les limites observées ; la marge de maintien et les coûts fixes ne sont pas modélisés.

Le calendrier est une reconstruction rétrospective **hypothétique**, le précontrôle des statuts repose sur une couverture supposée et la disponibilité des bougies à la clôture n’est pas vérifiée. Le carnet, le spread, la liquidité MES, la priorité et les droits des données restent à établir. La liquidation expérimentale diffère de la règle Julia historique. Les années 2021–2023 ont déjà été vues en recherche, et la stratégie Julia contenait une fuite de données futures. Une seule transaction sur cinq séances ne permet de conclure ni à la rentabilité d’ICT ni à la régularité des gains.

## Traçabilité locale

Les rapports et manifestes restent dans `results/`, exclus de Git. Les onze entrées de chacun des deux manifestes ont été contrôlées au moment des rejeux ; les sources ou assemblages locaux peuvent ensuite évoluer ; les configurations sont identiques après mise en commun du booléen. Les rapports n’embarquent pas le booléen : conserver avec chacun son manifeste et sa configuration pour identifier le scénario. Les empreintes démontrent une cohérence locale, pas l’authenticité fournisseur ni que les assemblages proviennent des sources inventoriées.

| Fichier | SHA-256 |
| --- | --- |
| `results/ict-esh3-risk55-drawdown-on-v1.json` | `B144FEA420DBB7D53E0F7436CC85A23FE4CC367435A1A4801160481D9315496D` |
| `results/ict-esh3-risk55-drawdown-off-v1.json` | `B144FEA420DBB7D53E0F7436CC85A23FE4CC367435A1A4801160481D9315496D` |
| `results/ict-esh3-risk55-drawdown-on-v1.manifest.json` | `979916078990B9D44B03E9CE1AF207BDE9B5B25B417CE76D2053DAEF585BF891` |
| `results/ict-esh3-risk55-drawdown-off-v1.manifest.json` | `40AC6CD1DAD86F620277B59B3B5F4D98D0132EC805E0C3C7F47F06291BD8116A` |
| `configs/ict-pilot-risk55-drawdown-on.json` | `164E464F0BFA0F7CAF4604C8C4465AEBEA8B8D0DDCF45DB89AFF09B6689A6985` |
| `configs/ict-pilot-risk55-drawdown-off.json` | `887DF92EA366E0F40DBCE4BE7FE3DFF533F5A4533BC708FCA315AFA7803C7AC3` |
| `docs/protocole-ict-risque-assoupli-v1.md` | `210D8DEB2B825334CE415F1F1E70ECA22AF04EE7F6EAA1AE835DFD7069618B27` |
