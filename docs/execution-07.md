# Vague 7 — exécutions simulées

Les prix et les commissions sont en USD. Le paramètre JSON `slippageBps` vaut zéro par défaut. Il indique le glissement défavorable **par côté** en points de base, un point valant 0,01 %. Il s'ajoute aux commissions aller-retour du scénario. Ne pas compter deux fois le même coût dans les deux réglages.

## Chronologie

1. Au début de chaque minute, le moteur clôture les stops détectés dans la minute terminée. Pour un titre détenu, un plus bas inférieur ou égal au stop entraîne une sortie au plus bas de cette minute, avec glissement vendeur. Le journal enregistre `Stop` et le détail `MinuteLow`. Cet horodatage indique le moment de constatation. La seconde du franchissement reste inconnue.
2. Les premiers échanges de la minute suivante servent à valoriser les positions. Un gap sous le stop entraîne la vente au prix d'ouverture observé, avec glissement. La liquidation programmée à cinq minutes de la clôture prime si elle est déjà exigible.
3. Les entrées utilisent seulement les prix ponctuels disponibles. Une position ouverte au début de la minute est exposée au plus bas de cette même minute. Aucune libération de risque liée à ce plus bas ne peut bénéficier aux entrées simultanées. Les franchissements haussiers entre deux ouvertures restent ignorés.
4. Le prix d'achat est majoré du glissement et arrondi au pas supérieur. Une vente est minorée puis arrondie au pas inférieur. Le risque réservé inclut le glissement prévu au stop en plus des frais. Une baisse brutale peut dépasser cette réserve. Les fonds en attente de règlement entrent dans la valorisation et restent indisponibles pour les achats.

## Contrôles et limites

Une observation synthétique sans `lowUsd` conserve le modèle ponctuel. Un plus bas doit être positif, commencer sur une minute entière et rester compatible avec l'ouverture arrondie à un demi-pas près. Les observations superposées sur un même titre et les glissements négatifs ou supérieurs ou égaux à 10 000 points sont refusés.

Le plus bas comme prix de sortie constitue une hypothèse volontairement pénalisante. Ce scénario ne reconstitue ni la trajectoire à la seconde, ni le carnet, ni des exécutions partielles. Le maximum d'excursion défavorable inclut les creux observés. L'excursion favorable reste échantillonnée aux prix ponctuels. Les creux de titres différents ne sont pas assimilés à une valorisation simultanée du portefeuille.
