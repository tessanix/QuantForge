# ICT ESM3 — comparaison exploratoire du verrou de drawdown

## Résultats

Les deux rejeux appliquent le [protocole figé](protocole-ict-esm3-risque55-v1.md) à deux comptes fictifs initialisés séparément à 2 200 USD, sur le seul contrat ESM3. Le calendrier contient 14 séances : cinq d’amorçage du 20 au 24 mars 2023, puis neuf de diagnostic du 27 mars au 6 avril. La dernière semaine est partielle ; le parcours s’arrête le 6 avril à 21 h UTC. Les rapports sont complets selon ce calendrier **hypothétique**, sans position, ordre ou risque réservé en fin de parcours.

| Mesure | Verrou activé | Verrou désactivé |
| --- | ---: | ---: |
| Capital initial | 2 200 USD | 2 200 USD |
| Propositions de signal | 37 | 30 |
| Refus `InsufficientRiskBudget` | 12 | 25 |
| Refus `Suspended` | 24 | 0 |
| Transactions closes | 1 | 5 |
| Résultat net simulé | −29,75 USD | +37,50 USD |
| Capital final | 2 170,25 USD | 2 237,50 USD |
| Drawdown maximal observé en montant | 131,25 USD | 154,75 USD |
| Drawdown maximal observé en fraction | 5,71 % | 6,73 % |

Les maximums en montant et en fraction sont calculés séparément et peuvent correspondre à des instants distincts. La valeur de compte est observée aux ouvertures, sorties et clôtures M1 ; ces drawdowns ne mesurent pas nécessairement les creux intraminute ni les pertes possibles en cas de gap. Les deux parcours ont leurs propres réservations et limites : les propositions ne constituent pas un panier fixe de transactions indépendantes.

## Effet observé du verrou

Les deux comptes exécutent le même premier trade le 28 mars : une vente MES, close à la liquidation avec −29,75 USD nets. Dans le scénario activé, le premier événement `DrawdownLimit` est enregistré le **28 mars à 20 h 02 UTC**, pendant que la position est encore ouverte, à une valeur de compte projetée de 2 170,25 USD. La position reste protégée et est liquidée à 20 h 45 UTC. Le verrou persistant empêche ensuite les nouvelles entrées jusqu’à la fin du bloc ; les sept événements ultérieurs signalés au début des séances ne sont pas sept suspensions indépendantes.

Le drawdown se mesure depuis un sommet de valeur de compte, y compris les gains latents observés, et non uniquement depuis les 2 200 USD initiaux. La trace reconstituée situe ce sommet projeté à **2 297,75 USD à 17 h 59 UTC**, au prix ES de 3 980,75 points ; le seuil de 5 % associé vaut **2 182,8625 USD**. À 20 h 02, la valeur projetée est de 2 170,25 USD, soit un drawdown de **127,50 USD ou 5,55 %** depuis ce sommet : le verrou se déclenche. Le maximum observé de **131,25 USD ou 5,71 %** intervient à 20 h 33, position encore ouverte ; la transaction se clôt ensuite à −29,75 USD par rapport au capital initial. Les valeurs projetées intègrent les frais et le glissement de sortie supposé. Ces observations M1 ne prouvent aucun remplissage MES et ne garantissent pas une borne maximale de perte.

Sans ce verrou, quatre transactions supplémentaires sont simulées, pour un total net de +37,50 USD au lieu de −29,75 USD. L’écart final de 67,25 USD correspond aux quatre transactions supplémentaires de ce parcours, mais il dépend de cet échantillon, de la chronologie et des hypothèses : il ne prouve pas qu’il soit préférable de supprimer le verrou. Les plafonds journaliers et hebdomadaires restent actifs dans les deux comptes ; aucune suspension de ces limites n’est enregistrée.

## Transactions simulées sans verrou

Les heures ci-dessous sont en UTC. Le premier trade est commun aux deux scénarios ; les quatre suivants ne figurent que dans le compte sans verrou.

| Entrée | Sens | MES | Prix d’entrée | Prix de sortie après glissement | Sortie | Net USD |
| --- | --- | ---: | ---: | ---: | --- | ---: |
| 28/03 16:16 | Vente | 1 | 4 000,75 | 4 006,50 | Liquidation | −29,75 |
| 29/03 17:06 | Achat | 1 | 4 043,00 | 4 059,75 | Liquidation | +82,75 |
| 03/04 18:36 | Achat | 1 | 4 143,50 | 4 151,00 | Cible | +36,50 |
| 05/04 19:16 | Vente | 1 | 4 110,50 | 4 119,00 | Stop | −43,50 |
| 06/04 19:01 | Vente | 1 | 4 130,25 | 4 131,75 | Liquidation | −8,50 |

Chaque opération suppose un MES, 1 USD de frais aller-retour et un tick de glissement défavorable à la sortie, soit 1,25 USD. Le rapprochement du scénario sans verrou donne **+48,75 USD bruts avant glissement et frais − 6,25 USD de glissement − 5 USD de frais = +37,50 USD nets**. Le scénario avec verrou correspond au premier trade : −27,50 USD bruts, moins 1,25 USD de glissement et 1 USD de frais. Un événement de relèvement du stop est enregistré le 3 avril dans le scénario sans verrou, avant la sortie sur cible.

## Hypothèses et portée

Les deux scénarios conservent 2 200 USD initiaux, un budget de risque théorique fixe de 55 USD par opération, des limites de perte de 110 USD par séance et 220 USD par semaine, et un seuil de drawdown de 5 % lorsqu’il est activé. La marge MES supposée vaut 1 000 USD. Ces seuils, choisis après observation des premiers refus ESH3, sont élevés pour le capital retenu ; ils ne constituent ni barème réel ni recommandation. Les stops, budgets, marges et limites observées ne garantissent pas la perte maximale.

Le calendrier et les dates de transaction restent rétrospectifs et hypothétiques. Les statuts sont vérifiés en précontrôle sous hypothèse de couverture complète ; la disponibilité des bougies à la clôture est supposée. Les prix ES ne prouvent pas des fills MES. Spread, carnet, liquidité réelle, priorité, glissement d’entrée, coûts fixes, appels de marge, droits et fiscalité ne sont pas établis. La liquidation expérimentale diffère de la règle Julia historique, et les touches simultanées d’ordre inconnu sont refusées. Le code Julia initial comportait une fuite de données futures et un ATR erroné ; ce moteur causal constitue une variante distincte.

Le [premier pilote ESH3](resultats-ict-risque-assoupli-v1.md), avec mêmes budgets mais compte séparé, a produit une transaction et +6,50 USD nets dans chacun de ses deux scénarios, sans déclenchement du verrou. Il ne faut pas additionner ces résultats à ceux d’ESM3 ni prétendre à une série continue de contrats. Les deux périodes et paramètres ont déjà participé à la recherche ; cinq transactions ou moins sur neuf séances ne démontrent ni rentabilité future ni régularité des gains.

## Traçabilité locale

Rapports et manifestes restent dans `results/`, exclus de Git. Les manifestes identifient les configurations, calendrier, données, statuts, protocole, assemblages et instantané de source ; les empreintes assurent la cohérence locale, non l’authenticité fournisseur ni la correspondance garantie entre sources et binaires. Les deux configurations ne diffèrent que par le booléen de drawdown ; conserver chacune avec son manifeste et son rapport.

Les rapports V1 initiaux ont été conservés. Une modification limitée à l’aide console a été compilée après leur première exécution ; les mêmes rejeux ont été répétés en V2. Les rapports V1 et V2 correspondants sont **identiques octet pour octet** ; les manifestes restent distincts et les V1 ne sont pas écrasés.

| Fichier | SHA-256 |
| --- | --- |
| `results/ict-esm3-risk55-drawdown-on-v1.json` et `...-on-v2.json` | `DDE4EC46A8A4D68A9404E89CA2DE10975093DDCD9F2FD194F9AFB6D65455DAB9` |
| `results/ict-esm3-risk55-drawdown-off-v1.json` et `...-off-v2.json` | `40CD7B83BA38D0984B2F3218126A04181D2A95D22895D8A46CCF1E1C8C4FFE22` |
| `results/ict-esm3-risk55-drawdown-on-v2.manifest.json` | `2DB43A1E975C5FCFE3E13B6120553B7A64A62A0D7475D7D369062FEB7367B7C8` |
| `results/ict-esm3-risk55-drawdown-off-v2.manifest.json` | `71AA5027D85C59B5EFC25EA6EEBCB9EF4C93D5D5590047145838F54A929876D2` |
| `configs/ict-pilot-risk55-drawdown-on.json` | `164E464F0BFA0F7CAF4604C8C4465AEBEA8B8D0DDCF45DB89AFF09B6689A6985` |
| `configs/ict-pilot-risk55-drawdown-off.json` | `887DF92EA366E0F40DBCE4BE7FE3DFF533F5A4533BC708FCA315AFA7803C7AC3` |
| `configs/ict-esm3-pilot-sessions.json` | `4739280874CA6584A333477203F0211BE7318C0ED663263F3A3F2F2D6C203ED5` |
| `docs/protocole-ict-esm3-risque55-v1.md` | `E90147936B604DCF810671472522C59650C2BB1CB49CD8BEEB5334B5DA873B7F` |
