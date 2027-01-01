# Dates CME — protocole de recoupement des statistiques

## Objet

Ce protocole est défini avant l’acquisition des séries complètes de statistiques des échéances ES 2021–2023. Il complète le [protocole général](../ichimoku/protocole-validation-ichimoku.md) sans le modifier. Il vise à documenter rétrospectivement les dates de transaction, pas à prouver qu’elles étaient connues au début de la séance ni à valider une stratégie. L’année 2026 reste préservée.

Selon la [documentation GLBX.MDP3](https://databento.com/docs/datasets/glbx-mdp3), le tag CME `TradingReferenceDate` de certaines statistiques journalières est normalisé en `ts_ref`. Il représente une date de référence, à ne pas convertir en fuseau local. Les statistiques peuvent être initiales, corrigées ou finales et publiées après la séance ; une date de réception n’est pas nécessairement la date de transaction. Ne pas utiliser les informations d’un message avant `ts_recv`, qui lui-même n’établit pas l’heure de réception de QuantForge.

## Acquisition et audit

Demander des devis gratuits pour les 13 symboles bruts de la reconstruction. Pour chaque symbole, conserver la borne de début de sa requête OHLCV et prolonger sa borne de fin de quatre jours calendaires, y compris au-delà du 31 décembre 2023 pour recevoir des statistiques relatives à cette année. Les requêtes sont par symbole brut, de début inclus à fin exclue. Les deux petits échantillons déjà acquis servent seulement au contrôle documentaire et ne seront pas écrasés. Les devis, fichiers, empreintes et éventuelles erreurs restent dans data/ ou results/, hors Git.

Auditer type de message, symbole, identifiant, horloges, ordre, date de référence, types de statistiques, éventuelles valeurs absentes, révisions et bornes de requête ; les snapshots ou corrections ne sont pas des décisions historiques. Pour chaque date de référence, enregistrer les messages, leur type et leur première disponibilité fournisseur, sans extrapoler une date à partir du jour de réception. Recouper ensuite les dates candidates avec les avis CME disponibles et les statuts, en conservant toutes les contradictions et absences.

La date de référence dans une statistique n’établit pas à elle seule les bornes exactes de séance, la disponibilité ex ante du calendrier, les jours fériés ni l’absence d’interruption. Le résultat est une table d’indices et de sources, non une table automatiquement autorisée pour le rejeu complet. Si une date ou une correspondance est ambiguë, la laisser non vérifiée. Le backtest complet demeure soumis au préflight des interruptions, bougies de frontière, dates de transaction, sources et règles d’exécution.
