# Protocole exploratoire ICT — risque assoupli à capital constant

## Statut et question

Ce protocole est figé avant les deux nouveaux rejeux. Il constitue une nouvelle expérience choisie après observation du [pilote précédent](resultats-ict-pilote-esh3.md), dont les 74 propositions ont été refusées au budget de 22 USD. Les paramètres et la période ont donc déjà participé à la recherche : ce n’est ni un essai indépendant ni une validation prospective. Préserver 2026 et conserver les résultats précédents comme témoin documentaire.

Question : sur les mêmes cinq séances, un budget de risque assoupli permet-il des entrées et, si oui, le verrou persistant de drawdown modifie-t-il la trajectoire ? Comparer deux comptes séparés, rigoureusement identiques à l’exception de `drawdownLimitEnabled`, activé ou désactivé. Les refus, suspensions, sorties et scénarios arrêtés doivent être conservés.

## Périmètre et hypothèses

Reprendre sans changement le périmètre, le calendrier hypothétique, les données ESH3, le précontrôle rétrospectif des statuts sous hypothèse de couverture, les signaux, les horaires et le modèle d’exécution du [protocole ICT précédent](protocole-ict-causal-v1.md). La première semaine du 29 janvier au 3 février 2023 sert à l’amorçage ; les cinq séances du 6 au 10 février constituent le pilote. Aucun changement de contrat, comblement de lacune ou résolution implicite d’ambiguïté. La disponibilité des bougies à la clôture reste supposée, non vérifiée. Le prix ES reste un proxy de remplissage MES sans carnet ni preuve de liquidité.

Conserver le capital fictif de **2 200 USD** et les hypothèses inchangées de marge par contrat, 10 000 USD ES et 1 000 USD MES ; frais aller-retour de 4 USD ES et 1 USD MES ; un tick de glissement à la sortie et aucun glissement supplémentaire à l’entrée. Le taux de référence 1 EUR = 1,10 USD est indicatif, sans conversion de performance réalisée. Aucun de ces montants ne constitue un barème de courtier.

Fixer un budget théorique de **55 USD par opération**, soit 2,5 % du capital initial, montant fixe en USD et non pourcentage recalculé. Fixer la limite de perte à **110 USD par séance** et **220 USD par semaine** ; le seuil de drawdown demeure **5 %**, activé pour le premier compte et désactivé pour le second. La désactivation ne supprime ni limites journalière et hebdomadaire, ni marges, ni frais, ni protections. Pour un MES, le risque initial modélisé est la distance au stop en points multipliée par 5 USD, plus 1,25 USD de glissement de sortie et 1 USD de frais. Ces règles peuvent permettre des entrées, sans les garantir.

Ces seuils sont élevés pour le capital retenu et servent uniquement à la simulation ; ils ne sont pas une recommandation pour un compte réel. Un gap, un remplissage imparfait ou des coûts différents peuvent dépasser le budget, les limites et la perte observée. La valeur de compte est surveillée aux ouvertures, sorties et clôtures M1 ; un creux intraminute peut échapper au contrôle. La marge de maintien, les coûts fixes et la fiscalité ne sont pas modélisés.

## Vérification et restitution

Figer deux configurations ne différant que par le booléen ; vérifier les empreintes des données, du calendrier, des statuts, du code et des rapports par les manifestes. Préserver les données et rapports locaux, sans écrasement. Les limites du précontrôle rétrospectif et des informations disponibles ne changent pas. Une erreur ou une ambiguïté doit arrêter le rejeu sans effacer un engagement et être signalée ; ne pas présenter un préfixe comme une période complète.

Rapporter capital, nombre de propositions, refus et motifs, contrats, transactions, frais, résultat net, drawdown observé, périodes effectivement traversées, suspensions et états finaux. Comparer les trajectoires et les dates du verrou ; si aucun verrou ne se déclenche, indiquer que la comparaison ne mesure pas son effet. Les deux comptes peuvent diverger en opérations et en exposition. Le précédent résultat à risque 22 USD est un témoin séparé, pas un scénario identique. Ce pilote ne démontre ni rentabilité future ni régularité des gains.
