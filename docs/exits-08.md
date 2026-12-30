# Vague 8 — variantes de sortie et hypothèses de prix

Les essais concernent les positions acheteuses ORB. Le fichier des options de backtest accepte deux clés facultatives et sensibles à la casse. Les valeurs par défaut préservent les règles de la vague 7. Un mode inconnu bloque le rejeu.

```json
{
  "stopFill": "MinuteLow",
  "exitMode": "Close"
}
```

## Prix de sortie sur stop

| stopFill | Hypothèse lorsque le plus bas atteint ou franchit le seuil |
|---|---|
| MinuteLow | Vente au plus bas de la minute, hypothèse pénalisante de référence |
| StopPrice | Vente au seuil actif, hypothèse favorable en l’absence de gap |

Un gap observé à l’ouverture sous le seuil déclenche une vente à ce premier prix observable dans les deux cas. Même sur la minute d’entrée, le prix retenu avant glissement ne dépasse jamais le premier échange si celui-ci est déjà sous le seuil. Le glissement vendeur est ensuite appliqué et le prix arrondi au pas inférieur. Les deux hypothèses constituent une étude de sensibilité. Elles ne garantissent pas un intervalle de performance réelle.

Le plus bas devient exploitable en fin de minute, avant la prise en compte des ouvertures suivantes. Le journal date la décision à cet instant et précise le modèle dans le champ `detail`. Une série sans plus bas reste traitée aux seuls prix ponctuels.

## Règles de sortie

Le risque initial par action R est le prix d’achat exécuté moins le stop initial, exprimé en USD hors frais. Le stop initial est fixé à partir de la fraction d’ATR puis arrondi au pas inférieur.

| exitMode | Règle ajoutée au stop initial et à la liquidation obligatoire |
|---|---|
| Close | Aucune. La liquidation obligatoire intervient cinq minutes avant la clôture. |
| Time60 | Vente au premier prix ponctuel observé au moins 60 minutes après l’entrée. |
| Target2R | Vente au premier prix ponctuel supérieur ou égal au prix d’entrée augmenté de 2 R. |
| Trailing | Relèvement du stop à chaque nouveau prix ponctuel permettant de garder une distance de 1 R, avec arrondi au pas inférieur et sans abaissement. |

La liquidation obligatoire et les stops déjà atteints sont prioritaires. Le stop suiveur relevé au début de la minute s’applique à son plus bas une fois la minute terminée. Les événements `StopRaised` contiennent les nouveaux seuils. Le champ `stopUsd` de la transaction conserve le seuil initial. Le budget réservé reste celui de l’entrée jusqu’à la vente.

La minute historique ne fournit pas la chronologie des extrêmes. L’objectif et le stop suiveur utilisent les premiers échanges des minutes, jamais les plus hauts futurs. Un franchissement transitoire entre deux observations peut échapper au système. L’objectif simule une vente au prix constaté avec glissement, sans garantie d’exécution à 2 R. Les frais aller-retour et le glissement par côté suivent les [règles d’exécution](execution-07.md).

## Lecture des comparaisons

Comparer chaque mode à coûts et modèle de stop constants. Puis comparer le même mode avec les deux hypothèses de prix. Vérifier les dates de suspension du portefeuille, la durée d’exposition, le nombre de transactions, le résultat après coûts et les creux observés. Une sortie différente peut libérer du risque ou déclencher la suspension plus tôt, donc modifier les entrées ultérieures. Un écart de résultat annuel n’isole pas à lui seul la qualité de chaque sortie individuelle.
