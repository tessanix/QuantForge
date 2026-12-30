# Vague 8 — signaux ORB vendeurs sur actions américaines

## Question

Combien de franchissements supplémentaires obtient-on en autorisant le sens vendeur tout en gardant trois candidats par séance ? L’étude reste hors du moteur de portefeuille. Aucun ordre, prix d’exécution, coût ou résultat financier vendeur n’est simulé.

## Méthode

Les dix symboles fixes de configs/universe-2023.json et leurs 120 lots SIP bruts couvrent 250 séances. Les indicateurs utilisent seulement les séances terminées. Après 14 séances d’initialisation, l’étude classe les candidats chaque jour à 9 h 35 à New York par volume relatif décroissant, puis par symbole. Les 236 séances sont étudiées indépendamment de la suspension du portefeuille acheteur. Le calcul inclut les franchissements qui auraient été refusés par le moteur de risque.

Les seuils du fichier configs/orb-v1.json restent inchangés. Pour la vente, seule une bougie initiale strictement baissière rejetée exclusivement pour sa direction par ORB V1 peut devenir candidate. Une bougie neutre est exclue. Le premier échange observé de chaque minute entre 9 h 36 et 10 h 29 incluses doit atteindre ou passer sous le plus bas des cinq premières minutes moins 0,01 USD. Un seul franchissement est compté par titre et séance. Le classement ignore les franchissements futurs. Les mouvements entre ouvertures de minutes ne sont pas observés. Les dates, symboles et horodatages des 251 franchissements acheteurs isolés concordent avec le rapport de référence de la vague 7.

## Résultats

| Classement | Signaux acheteurs | Signaux vendeurs | Total | Séances avec signal | Séances dans les deux sens |
|---|---:|---:|---:|---:|---:|
| Trois places acheteuses | 251 | 0 | 251 | 154 | 0 |
| Trois places vendeuses | 0 | 186 | 186 | 117 | 0 |
| Trois places partagées | 206 | 144 | 350 | 189 | 56 |
| Trois places par sens | 251 | 186 | 437 | 189 | 82 |

Avec trois places partagées, 144 franchissements vendeurs s’ajoutent et 45 acheteurs disparaissent. Le gain net atteint 99 signaux (+39,4 %) et 35 séances supplémentaires. Aucune séance avec un signal acheteur initial ne devient vide. Avec deux classements séparés, la capacité maximale double et les franchissements augmentent de 74,1 %. Les deux sens peuvent apparaître le même jour sur des titres différents. Aucun effet de diversification ou gain économique ne peut en être déduit. L’univers technologique est sélectionné rétrospectivement.

## Faisabilité pour un résident français

Le compte au comptant envisagé par QuantForge exclut les ventes à découvert. [IBKR Ireland](https://www.interactivebrokers.ie/support/faq/content/short-stock-28230467) demande un compte sur marge et au moins 2 000 USD de valeur liquidative. Le capital simulé de 2 200 USD laisse seulement 200 USD au-dessus de ce minimum. L’admissibilité du titulaire, les permissions, les exigences de marge par titre et les [règles de trading intrajournalier applicables au compte](https://www.interactivebrokers.ie/en/accounts/configuring-your-account.php) restent à confirmer auprès de l’entité contractante. Ces conditions actuelles ne reconstituent pas celles de 2023.

Pour les actions américaines, la [SEC décrit notamment les règles 203 et 201 de Regulation SHO](https://www.sec.gov/investor/pubs/regsho.htm). Vérifier la disponibilité de l’emprunt avant une vente et intégrer les restrictions de prix après une chute d’au moins 10 % exige des informations historiques absentes du cache minute. Une restriction de prix ne signifie pas une interdiction totale. Prévoir des données horodatées de disponibilité, taux et modalités de facturation, rappels de titres, rachats forcés, cotations et état des restrictions. Un arrêt de cotation peut empêcher de racheter à temps. Le risque de perte sur vente à découvert est théoriquement illimité.

Conserver le mode acheteur pour le compte au comptant. La suite éventuelle consiste à journaliser ces signaux théoriques et à mesurer la fraction réellement empruntable et exécutable avant tout essai de rentabilité.

## Reproduction hors ligne

Depuis la racine du dépôt, avec le cache et les paquets .NET déjà disponibles, exécuter les commandes suivantes. Le projet reste autonome, hors solution principale.

```powershell
dotnet test integrations/ShortStudy/Tests
dotnet run --project integrations/ShortStudy
```

Le fichier results/short-2023.json contient la configuration, les totaux et les sélections par séance. Les tests couvrent les filtres, les seuils, la fenêtre et le départage des candidats.
