# Minutes sans bougie et calendriers de recherche

## Règle commune

Un moteur peut poursuivre un diagnostic historique avec un calendrier approximatif déclaré avant le calcul. Le calendrier précise le fuseau, les dates de séance, les pauses, les bornes, la liquidation et les hypothèses de disponibilité. Conserver son fichier et son origine dans l'expérience. Une minute absente en séance ne devient pas une pause planifiée. Ne déduire ni cours, ni volume, ni absence certaine de transaction du silence de la source.

| Situation | Conduite en recherche |
| --- | --- |
| À plat | Invalider les indicateurs et références affectés. Bloquer les signaux d'entrée jusqu'à la reconstruction de toutes les informations nécessaires à la décision. |
| Entrée en attente | Annuler l'entrée non exécutée à la détection. Consigner le motif et ne libérer que les réservations correspondantes. |
| Position ouverte | Maintenir le stop, la cible, les ajustements déjà décidés, les réservations et les limites de risque. Traiter les protections dès le premier prix observable, même pendant une suspension. |
| Trajectoire inconnue | Marquer la période sans observation. Aucun déclenchement, ajustement ou prix ne peut être antidaté. Les extrêmes, les pertes et les sorties simulées peuvent être inexacts. |
| Reprise impossible | Conserver le dernier état, l'engagement et le motif d'arrêt dans un rapport incomplet. |

Une approximation peut accélérer la comparaison de stratégies. Elle peut aussi supprimer des occasions ou masquer un stop franchi puis retracé. Comparer les scénarios avec les mêmes conventions. Rapporter les périodes inexploitables, dont celles en position. Recontrôler les horaires, les données et le modèle d'exécution avant toute conclusion prospective.

## Application à ICT

Le mode ICT `Replay` lit `allowMissingMinutes` dans le JSON du compte. L'absence de ce champ ou la valeur `false` conserve le rejet strict des lacunes. La valeur `true` active la convention exploratoire. Les fichiers [d'options](../../../configs/ict/strategyProfiles/ict-long-22-on.json) et [de séances](../../../configs/ict/tradingSessions/ict-gaps-esm3-sessions.json) en donnent un exemple. Les contrôles d'identité, de statut et de chronologie s'appliquent dans les deux modes.

Le flux accepte une ou plusieurs minutes absentes entre deux observations de la même séance. Il exige encore l'ouverture, la liquidation de 16 h 45 New York et la dernière minute. Un événement de statut non géré, un doublon, une barre hors calendrier ou une double touche ambiguë restent des causes de refus ou d'arrêt. Le calendrier ICT fourni à la console reste hypothétique. Une pause entre séances conserve sa convention habituelle.

La détection intervient à l'ouverture suivante, supposée observable à cet instant. Une entrée en attente est annulée avant son éventuelle exécution. Le courtier ICT ne réserve qu'au remplissage. Si le prix de reprise franchit un stop, la sortie simulée utilise ce prix avec le glissement défavorable configuré. Si la reprise tombe à la liquidation, celle-ci garde la priorité. La clôture, le haut et le bas de la minute de reprise n'interviennent qu'à sa réception. Aucune variation du solde ni du drawdown n'est calculée sur un prix inventé.

Le moteur abandonne le M5 incomplet, reconstruit l'ATR et attend 21 M5 complets consécutifs pour les pivots. Le H4 et le cumul depuis minuit repartent à leur prochain ancrage. Une séance ou une semaine touchée ne peut devenir une référence complète pour la période suivante. Un jour antérieur manquant empêche le calcul du biais lorsque ce dernier en dépend. Les références déjà terminées et fiables restent utilisables. Le contexte injecté directement reste sous la responsabilité de l'appelant, et le moteur refuse les agrégats qui recouvrent une lacune détectée.

Dans le rapport exploratoire, `result.missingMinuteGaps` contient les intervalles UTC de `startUtc` inclus à `resumedAtUtc` exclu, l'état de la position et de l'entrée en attente ainsi que le stop en points. `contextReadyAtUtc` indique la première évaluation possible avec ATR, pivots et contexte de base après la dernière lacune. Une nouvelle lacune avant cette étape laisse la précédente à null. Ce champ ne garantit ni fenêtre d'entrée ouverte, ni biais disponible, ni signal. `complete=true` signifie que le moteur a atteint la fin prévue à plat selon le mode choisi. Une liste non vide indique une couverture partielle des observations.

## Portée

Cette décision fixe le comportement visé pour les moteurs de recherche. Le traitement ci-dessus est raccordé à ICT. Les chemins actions et Ichimoku conservent leurs contrats existants, notamment la [variante Ichimoku](../../donnees/lacunes-interruptions.md#variante-séances-réduites-et-minutes-sans-bougie--suivi) qui refuse un engagement pendant une lacune. Les anciens protocoles et rapports restent interprétables selon leurs propres hypothèses.

## Contrôle des lacunes

Utiliser le [protocole de contrôle ESM3](protocole-ict-lacunes-v1.md) pour le renouvellement des références. Les tests synthétiques couvrent séparément le stop à la reprise, l’annulation d’une entrée et le refus des frontières absentes.

Pour obtenir des observations exploitables, inventorier avant consultation des performances les semaines de référence complètes suivies de séances utilisables. Quand une lacune invalide la semaine courante, conserver les décisions passées et attendre la prochaine référence complète. Rendre compte du temps perdu pour éviter d'attribuer l'inactivité à la stratégie.
