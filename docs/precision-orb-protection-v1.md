# Précisions d’exécution — sortie ORB protection V1

Ces précisions sont figées avant le rejeu de `protocole-orb-protection-v1.md` (SHA-256 `81BB36FB3561793862A701DCCFF84DAA9B7B9A736B3AEBB3B23C0E6580706ABC`).

À une frontière minute, le plus bas de la minute achevée est traité avant le prix d’ouverture suivant, en supposant la bougie reçue à sa fin et cet ordre de réception. Cette disponibilité effective n’est pas prouvée. Un stop déjà franchi à l’ouverture est exécuté au prix ponctuel observé ; un stop franchi à l’intérieur de la minute est exécuté selon l’hypothèse `MinuteLow`. La cible et la protection ne sont déclenchées qu’au prix ponctuel ; elles ne sont jamais déduites rétrospectivement du plus haut de la minute. Comparer les métriques et les séances du témoin, indépendamment d’un éventuel nouveau champ d’option sérialisé.
