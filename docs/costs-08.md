# Vague 8 — coût d’un aller-retour sur actions américaines

## Analyse reproductible

Dans PowerShell 7.1 ou supérieur, depuis QuantForge, après le rejeu de la vague 7, exécuter les commandes suivantes.

```powershell
./Measure-Costs.ps1 -Report results/orb-2023.json -OutputPath results/costs-2023.json
./tests/Test-MeasureCosts.ps1
```

Le script relit les transactions acheteuses en décimal et vérifie les frais, le résultat de chaque position et les totaux du rapport. Les seuils sont calculés **à transactions inchangées**. Les mêmes entrées, sorties, volumes et dates sont conservés. Une modification des coûts dans le moteur peut changer les quantités, la trésorerie disponible et la date de suspension. Une comparaison de stratégies doit donc utiliser des rejeux complets.

## Référence historique 2023

La simulation ORB V1 comprend 178 allers-retours sur 877 actions achetées et autant revendues, pour un nominal d’entrée cumulé de 74 675,04 USD. Les frais annuels de 154,470016 USD se décomposent ainsi.

| Poste simulé | Total USD | Par aller-retour USD |
|---|---:|---:|
| Gain brut après les prix d’exécution simulés | +79,13 | +0,44455 |
| Part fixe de 0,70 USD | −124,60 | −0,70000 |
| Part variable de 4 points de base du nominal d’entrée | −29,870016 | −0,16781 |
| Gain net | −75,340016 | −0,42326 |

À trajectoire identique, supprimer la part variable laisse une perte de 45,47 USD. Supprimer la part fixe laisserait un gain de 49,26 USD. Il s’agit d’expériences comptables pour isoler chaque poste. Les deux minima de courtage Fixed seuls représenteraient 356 USD et produiraient une perte de 276,87 USD.

### Seuil de rentabilité

Avec G le gain brut en USD, N le nombre de transactions, V le nominal d’entrée cumulé en USD, F le coût fixe aller-retour en USD et B le coût variable aller-retour en points de base, le résultat est égal à G − N × F − V × B / 10 000.

- La moyenne de frais maximale G / N est de **0,44455 USD** contre 0,86781 USD simulé. Rapportée à V, la limite est de 10,597 points de base contre 20,686 observés.
- À B = 4, le forfait maximal (G − V × B / 10 000) / N est de **0,27674 USD** par aller-retour.
- À F = 0,70 USD, le coût fixe consomme déjà plus que le gain brut. Aucun taux variable positif ou nul ne permet l’équilibre.
- Un seuil JSON nul au sens `null` signifie qu’il est impossible ou indéfini. Le nombre 0 est un véritable seuil de rentabilité. Les moyennes sont indéfinies en l’absence de transaction.

## Hypothèses IBKR pour un compte individuel en France

Le [barème officiel des actions américaines d’Interactive Brokers Ireland](https://www.interactivebrokers.ie/en/pricing/commissions-stocks.php) donne les ordres de grandeur ci-dessous pour les actions entières. Ces tarifs servent à une analyse de sensibilité actuelle, sans reconstituer la facturation historique de 2023. Vérifier l’entité du compte, les tarifs individuels et le routage effectivement utilisés avant toute simulation prospective.

| Formule | Commission par action et par côté | Minimum par ordre | Minimum pour deux ordres |
|---|---:|---:|---:|
| Tiered, premier palier jusqu’à 300 000 actions mensuelles | 0,0035 USD | 0,35 USD | 0,70 USD |
| Fixed | 0,005 USD | 1 USD | 2 USD |

Les 178 positions comprennent chacune de 1 à 19 actions. Chaque jambe représente au moins 260,82 USD. Ces transactions atteignent uniquement les minima des commissions de base. Le tableau américain affiche un plafond de 1 % et une note de section mentionne 0,5 % en Tiered. Aucun des deux ne s’applique à cet échantillon. Le script masque les hypothèses de minima en dehors d’un domaine conservateur de 1 à 100 actions et de 100 USD au moins par jambe. Pour Tiered il limite aussi le volume total analysé à 300 000 titres sur les deux côtés, en supposant qu’il n’y a pas d’autres transactions sur le compte.

Les ordres API en routage direct ne bénéficient pas du modèle Tiered selon la note du barème IBKR. SmartRouting permet les deux formules. Un nouvel ordre ou une modification après exécution partielle peut multiplier les minima. Les frais réglementaires et, en Tiered, les frais de marché, de compensation et autres frais ou remises dépendent notamment du routage et de la date. Les 4 points de base du modèle restent hypothétiques. Ne pas additionner une estimation de spread et de glissement à une ligne qui les comprend déjà. Le glissement explicite du moteur modifie les prix exécutés et est donc déjà compris dans G.

Le [barème de change IBKR](https://www.interactivebrokers.ie/en/pricing/commissions-spot-currencies.php) indique un ajustement habituel de 0,03 % pour la conversion automatique, à la discrétion du courtier. Sa fréquence dépend de la gestion réelle des devises. Le moteur part de liquidités en USD avec un taux fixe USD/EUR. Il exclut change effectif, fiscalité, données et infrastructure. Une hausse du capital seule peut laisser les quantités inchangées si les limites de position ou de risque restent contraignantes.

Enfin, [IBKR précise les restrictions du compte cash](https://www.interactivebrokers.ie/support/faq/content/order-being-rejected-due-insufficient-696234238). Les achats nécessitent des fonds réglés et le compte ne permet pas l’emprunt de titres. Les signaux vendeurs éventuels restent une étude séparée. Un calcul de coûts pour une position à découvert devrait intégrer au préalable son éligibilité et les conditions réelles d’emprunt.
