# Mémoire du projet

Le propriétaire définit objectifs et contraintes. La conversation principale coordonne le développement. Le fil Questions annexes sert aux explications ponctuelles. Les agents sont activés par mission. Les décisions durables sont consignées ici.

## Objectif et périmètre
Construire le week-end une plateforme de recherche locale pour un développeur basé à Paris. Cible à terme de moins de 3 h de maintenance par semaine. Budget de services de 50 à 100 €/mois maximum. Capital envisagé de 2 000 €. Les 1 000 €/mois souhaités à terme restent une ambition sans rendement démontré.

Le [témoin ORB](recherche/orb.md) utilise des actions américaines, en achat seul, sans levier, avec sorties en séance. Le choix du marché et du courtier reste ouvert.

## Décisions d'architecture
| Décision | Motif et conséquence |
|---|---|
| ADR-001 · .NET 10 et C# 14 | Cible commune avec LEAN, centralisée dans Directory.Build.props |
| ADR-002 · Monolithe modulaire | Exploitation locale simple, extraction de services si un besoin mesuré apparaît |
| ADR-003 · Adaptateur LEAN | Domaine indépendant, préserver les mêmes règles en simulation et en exécution. Sonde isolée tant que les dépendances signalées restent à examiner |
| ADR-004 · Console et JSON strict | Expériences scriptables, rejet des paramètres inconnus ou dupliqués |
| ADR-005 · Unités explicites | decimal pour prix et budgets, long pour volumes, double pour statistiques. UTC pour les instants, calendrier de New York pour les séances |
| ADR-006 · Traçabilité | Distinguer signal, décision, ordre, exécution partielle et position. Journaliser les refus et les informations disponibles à la décision |
| ADR-007 · Reproductibilité | Conserver version du code, configuration, données, coûts, graines et résultats, y compris les échecs |
| ADR-008 · Catalogue | Recherche → backtest → simulation prospective → éligible → actif → suspendu ou archivé. Versionner les modifications, conserver les échecs |
| ADR-009 · Risque | Centraliser les réservations de cash et de risque. Surveiller séparément incidents techniques, pertes et dérive statistique. Suspension automatique envisagée, réactivation et remplacement soumis à validation humaine |
| ADR-010 · Coordination | Missions limitées et revues indépendantes selon [AGENTS.md](../AGENTS.md) |

## Feuille de route
1. Fondations du domaine, dimensionnement, horloge injectable et tests.
2. Adaptateur et rejeu d'une séance synthétique, puis contrôle de la qualité des données historiques.
3. ORB de référence et témoins, frais et glissement, portefeuille et rapports par expérience.
4. Simulation prospective, suivi des stratégies en parallèle, alertes et rapprochement. Examiner les stratégies alternatives et le ML sur leur apport net.
5. Le passage au réel fera l'objet d'une décision distincte. Prévoir la possibilité de rester entièrement en liquidités.

Consulter la [fiche de reprise](reprise.md) avant de reprendre une tâche.

## ADR-011 · Option C
Le moteur spécialisé reste propriétaire. LEAN intervient comme contrôle indépendant hors solution. La décision sur le courtier réel reste ouverte. Conserver une seule autorité sur les réservations et le solde de chaque simulation.

## ADR-012 · Lacunes et calendriers approximatifs en recherche

Adopter la [règle commune](protocoles/ict/regle-lacunes-calendriers.md) pour les moteurs de recherche. Autoriser les calendriers approximatifs déclarés et reproductibles. En cas de minute absente, bloquer les nouveaux signaux jusqu'au retour des références nécessaires, annuler les entrées en attente et maintenir les protections des positions. Tracer les intervalles non observés et les hypothèses d'exécution. Conserver les protocoles stricts existants. Première application dans le mode exploratoire ICT.

## ADR-013 · Campagnes communes avant exploration massive

Les [campagnes](guides/campagnes.md) deviennent le format de restitution transversal. Conserver dans Git les protocoles, les plans reproductibles sans données sensibles et les décisions. Publier localement les mesures compressées, les justificatifs et une seule vue par campagne. Conserver les essais nuls, incomplets et en échec.

Faire de l'exploration paramétrique un chantier majeur en lien avec les [responsabilités des moteurs](architecture-backtests.md#responsabilités-des-moteurs). Les règles propres aux actifs restent sous la responsabilité de chaque moteur. Fixer avant sélection les voisinages, les témoins, le traitement des essais multiples et les fenêtres chronologiques. Préserver 2026 et distinguer toute validation prospective.

## ADR-014 · Essais typés sur observations préparées

Adopter l'[architecture proposée](architecture-backtests.md). La préparation est commune à un bloc compatible. Chaque simulation possède son compte, ses ordres, ses indicateurs et son moniteur. Conserver les règles de réservation et d'exécution propres à chaque parcours. Rechercher la parité avec les commandes individuelles avant toute optimisation.

Pour la [grille ICT](guides/campagnes.md#rejouer-une-grille-ict), seules les observations validées sont partagées entre essais d'un bloc. Recréer les agrégateurs et les fenêtres à chaque essai. Conserver les traces individuelles comme référence. Utiliser désormais le mode ICT de `experiment-run`.

[Ichimoku](guides/campagnes.md#rejouer-une-grille-ichimoku) rejoint les contrats d'essai. Partager la valorisation projetée ES/MES dans FuturesAccount. Conserver la réservation dès la soumission chez Ichimoku et au remplissage chez ICT. Le prix brut reste la base de clôture. Les deux courtiers choisissent séparément les instants de valorisation et conservent leurs validations de prix.

## ADR-015 · Détail des simulations et contrôle des candidats

Adopter les [trois niveaux de détail](guides/campagnes.md#niveaux-de-détail-et-rejeu). Les recherches débutent en Summary par défaut. Trades conserve les transactions clôturées. Full produit la trace native. Les séries par séance sont indépendantes. Le niveau ne participe pas aux identités scientifiques. Rejouer un candidat à code, binaires, paramètres et entrées inchangés. Vérifier la concordance des mesures avant publication. Garder le niveau réellement disponible dans le catalogue et les mêmes contrôles pour chaque travailleur.

## ADR-016 · Parallélisme et reprise des grilles

Garder un travailleur par défaut et paralléliser uniquement les comptes indépendants dans un bloc préparé. Limiter les calculs et les sorties en attente selon les [réserves et options](guides/campagnes.md#parallélisme-et-reprise). Le budget indique une capacité estimée. Un consommateur unique restitue les essais dans l’ordre du plan. Exclure les options d’ordonnancement de l’identité scientifique. À la demande, conserver les lots immuables sous verrou exclusif, vérifier la couverture et publier une campagne v1 dans un dossier distinct. La reprise exige le même détail et les mêmes entrées, y compris les binaires. Conserver les échecs et refuser un lot catalogué perdu ou altéré.

## ADR-017 · Nature des données et équivalence entre grilles

Préserver la nature enregistrée dans chaque manifeste et refuser les conflits explicites. Garder les anciennes campagnes intactes et signaler leurs contradictions connues à la lecture. Ajouter une [clé économique](guides/campagnes.md#regrouper-les-variantes-économiques) versionnée sans remplacer la clé de tentative. Une variante répétée reste dans l’historique des recherches. Séparer le comptage de la simulation et refuser toute option en position de destination.

## ADR-018 · Démarrage sans résultats antérieurs

Les définitions nommées sont la seule entrée des plans JSONL. Les grilles déduisent leur adaptateur du plan. Garder les contrôles de risque et les tests synthétiques indépendants des résultats privés. Versionner les entrées nécessaires et générer les références avec la version évaluée. La base active exclut les anciens rapports, les copies de migration et les comparateurs liés à des sorties figées. La suppression des rapports ne change pas le statut exploratoire des périodes déjà observées.

## ADR-019 · Emplacement des entrées et outils

Classer les [fichiers du projet](guides/commandes.md#où-ranger-les-fichiers) par stratégie pour les configurations, par provenance et transformation pour les données, par fonction pour les outils. Partager les observations entre stratégies. Séparer les séances choisies par le protocole des calendriers candidats. Conserver les scripts locaux hors Git jusqu’à leur revue. Vérifier les références imbriquées sans exiger d’historique privé. Lors de l’import, associer les paramètres anciens à une copie locale unique par nom, longueur et empreinte.

## ADR-020 · Préparation des lots ES

Préparer les partitions et les justificatifs de statut dans une destination neuve avec les [commandes C#](guides/commandes.md#préparer-et-contrôler-un-lot-databento-es). Contrôler les octets et analyser la couverture avant les campagnes. Séparer les écarts entre observations des lacunes du calendrier candidat. Le diagnostic reste rétrospectif et indépendant des décisions de trading.
