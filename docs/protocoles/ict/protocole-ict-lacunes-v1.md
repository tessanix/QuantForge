# Vérification technique des lacunes ICT

La [définition ESM3](../../../configs/ict/experimentDefinitions/experiment-ict-gaps.json) utilise les séances hypothétiques du 10 au 21 avril 2023. Les cinq premières séances doivent alimenter la référence de la semaine suivante. Chaque séance s’étend de 22 h la veille à 21 h UTC, avec liquidation à 20 h 45 UTC.

Utiliser le [profil à 22 USD](../../../configs/ict/strategyProfiles/ict-long-22-on.json), un compte initial de 2 200 USD, des limites de perte de 22 et 44 USD par séance et par semaine et un verrou actif à 5 %. Les règles de signal du [témoin ICT](protocole-ict-causal-v1.md) et les contrôles de provenance restent applicables. Les prix ES tiennent lieu de prix MES.

Rapprocher les intervalles non observés des minutes attendues. À plat, refuser les signaux tant que le contexte est incomplet. Vérifier la [politique de protection](regle-lacunes-calendriers.md) séparément sur données synthétiques. Une semaine incomplète interdit de construire la référence suivante. Distinguer une absence de signal d’un arrêt anticipé. Cette fenêtre a déjà été observée et sert au diagnostic du traitement des lacunes.
