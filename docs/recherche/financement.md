# Instruments, courtiers et financement

## Instruments

**Instruments et courtiers : étude de faisabilité pour QuantForge**

### Objet et statut

Recherche documentaire consultée le 31 décembre 2026 pour un développeur résident français, avec un capital envisagé de 2 000 EUR. Elle compare des possibilités techniques ; elle ne recommande ni produit, ni intermédiaire, ni passage en réel. Les tarifs, marges, autorisations, instruments proposés et conditions d'API dépendent notamment de l'entité du courtier, du compte, de la résidence et du moment. Aucun compte n'a été connecté, aucun ordre envoyé, aucune donnée de marché de 2026 n'a été utilisée pour un backtest ou une optimisation ; cette période reste réservée selon le protocole.

Les prix et performances du témoin ES/MES 2021–2023 ne valident pas un autre instrument. Les données nécessaires à son évaluation, son univers, ses coûts et sa méthode de simulation doivent être définis avant toute comparaison. Le compte cible est distinct de la totalité de l'épargne personnelle ; les pertes et leurs conséquences doivent être supportables.

### Instruments envisagés

| Instrument | Points techniques | Points critiques pour un petit compte |
| --- | --- | --- |
| **MES : Micro E-mini S&P 500** | Future CME de 5 USD par point d'indice ; pas de 0,25 point, soit 1,25 USD par tick. Source : [fiche CME MES](https://www.cmegroup.com/markets/equities/sp/micro-e-mini-sandp-500/specs). Achats et ventes à découvert sont possibles en principe, sous réserve d'autorisations. | Le risque par contrat reste significatif pour 2 000 EUR ; appel de marge, gap et perte supérieure à la marge sont possibles. Le témoin utilise les prix ES comme proxy MES et ses 1 000 USD de marge sont fictifs : ni exécution ni marge réelle ne sont validées. |
| **NES : E-nano S&P 500** | Future CME d'un dixième du multiplicateur MES : 0,50 USD par point. Son pas est **0,50 point**, soit 0,25 USD par tick, et non le pas de 0,25 point du MES. Voir [FAQ CME](https://www.cmegroup.com/articles/faqs/faq-e-nano-equity-index-futures.html) et [spécification NES](https://www.cmegroup.com/markets/equities/sp/e-nano-sandp-500/specs). | La granularité financière plus faible peut faciliter le dimensionnement, sans garantir l'adéquation du risque ni une exécution. Le pas, les arrondis, l'écart de prix, les quantités disponibles, frais et changements de contrat doivent être modélisés sur des données de l'instrument. L'annonce de cotation initiale est le 24 août 2026 : il n'existe pas de négociations NES réelles 2021–2023 ([avis CME](https://www.cmegroup.com/notices/electronic-trading/2026/08/20260817.html)). 2026 reste fermée à toute évaluation ; pas de volume ou de performance NES étudié ici. |
| **Actions ou ETF UCITS, achat au comptant** | Recherche possible sur des titres et ETF européens accessibles avec compte adapté ; sans emprunt ni vente à découvert dans le scénario envisagé. L'[AMF](https://www.amf-france.org/fr/espace-epargnants/comprendre-les-produits-financiers/placements-collectifs/trackers-etf) décrit les ETF, frais, risques de change et d'écart de suivi. | Risque de perte de capital persistant. Horaires, devise, spread, fractionnement, opérations sur titres et disponibilité diffèrent des futures ; un ETF n'est pas le future ES. Une stratégie long/short ne se transpose pas mécaniquement en achat seul. Les minimums de courtage peuvent être importants pour de petites opérations ; l'éligibilité des titres et, le cas échéant, au PEA doit être vérifiée pour chaque produit et compte. |
| **CFD** | Contrat dérivé avec l'intermédiaire, sans détention du sous-jacent ; coûts et cotations propres au contrat. | Effet de levier et risque élevés, spread et éventuels frais de financement ; le cours peut diverger du sous-jacent. Les protections réglementaires dépendent de la juridiction, du statut du client et du prestataire. L'[AMF décrit ces risques et restrictions](https://www.amf-france.org/fr/espace-epargnants/comprendre-les-produits-financiers/produits-complexes/cfd). Ce n'est pas un substitut à une stratégie non validée. |

Un stop n'assure pas un prix de sortie ni une perte maximale lors d'un saut de marché. Un compte au comptant pour des achats d'actions sans emprunt et un compte autorisant des futures sont des usages distincts : l'absence d'emprunt de titres ne supprime pas le levier économique des futures.

### Coût minimal : illustration NES, pas un backtest

Le [barème publié par Interactive Brokers Ireland](https://www.interactivebrokers.ie/en/pricing/commissions-futures.php?re=amer) classe MES et NES dans la même catégorie et affiche, au premier palier et sous les conditions indiquées, **0,25 USD par contrat et par côté**, soit 0,50 USD pour un aller-retour entièrement exécuté. Ce montant est la **commission IBKR seule** : des frais de bourse et réglementaires, selon le compte et le marché, ainsi que le spread, le glissement, les données et le change, restent à vérifier. Ne pas supposer que les barèmes de l'entité effectivement retenue ou de l'API sont identiques, ni additionner des composantes sans vérifier leur inclusion.

À seule fin d'ordre de grandeur, si l'on divisait mécaniquement par dix le **brut théorique du témoin MES** de 7,19 USD par contrat et que les mêmes opportunités et exécutions existaient sur NES, on obtiendrait environ **0,719 USD par opération**. La commission seule de 0,50 USD et un tick de sortie NES de 0,25 USD totaliseraient 0,75 USD, avant les autres coûts. **Ce n'est ni un résultat NES ni une estimation de rendement** : le pas de prix NES, les arrondis, les frais, le carnet et les fills diffèrent ; le témoin lui-même n'est pas validé. Ce simple seuil montre pourquoi un contrat plus petit peut être moins viable après frais, et motive la vérification des tarifs avant tout développement spécifique.

### Courtiers et automatisation : premières vérifications

| Piste | Éléments disponibles publiquement | Points à confirmer pour le compte français |
| --- | --- | --- |
| **Interactive Brokers** | [TWS API / Web API](https://www.interactivebrokers.com/support/faq/content/ibkrs-apis-free-use-629298955) et environnement paper documentés ; le barème Ireland énumère MES et NES. L'utilisation de l'API elle-même est indiquée sans frais, avec exceptions possibles selon l'origine des ordres et le mode d'intégration. | Entité d'ouverture, autorisations produit et expérience, disponibilité exacte de NES, commissions tout compris, marge et liquidation, données API et fonctionnement de l'authentification/reconnexion. L'[API de données](https://www.interactivebrokers.com/docs/tws-api/doc/md/market-data-limitations) dépend des droits et, en général, d'un abonnement. La documentation distingue [données TWS et API](https://www.interactivebrokers.com/docs/market-data/tws-data-vs-api-data). |
| **Saxo** | La page [Saxo France](https://www.home.saxo/fr-fr/products/futures) annonce des futures micro et une commission indicative de 3 USD par côté pour l'E-mini S&P 500, **pas pour MES ou NES**. [OpenAPI](https://developer.saxobank.com/openapi/learn/environments) comporte un environnement SIM ; la demande d'accès à une application réelle exige notamment une application SIM préalable. | Prix et accès précis MES/NES, conditions France, marge, accès individuel OpenAPI, droits de données et coût de change ; la page de commissions détaillées consultée ne permet pas de confirmer le tarif de ces deux contrats. Ne pas extrapoler 3 USD à MES ou NES. |
| **Alpaca** | [API de trading et paper actions/crypto](https://docs.alpaca.markets/us/docs/paper-trading), déjà connues du projet. Une simulation paper ne démontre ni les fills ni les coûts réels. | Documentation consultée ne documentant pas le trading des futures CME ; ne pas supposer l'accès à MES ou NES, à des ETF UCITS européens, ni l'éligibilité d'un compte français. L'[ouverture non-US](https://alpaca.markets/learn/live-trading-account-non-us) dépend du pays et de l'éligibilité. |

Pour IBKR, la FAQ générale indique que des futures peuvent être négociés sur certains comptes « cash » sous conditions, mais avec dépôt de garantie et sans nécessairement bénéficier des marges intraday ; les permissions restent soumises au profil et aux règles applicables ([type de compte](https://www.interactivebrokers.com/support/faq/content/account-type-needed-trade-futures-127680353), [permissions](https://www.interactivebrokers.com/support/faq/content/requirements-qualify-futures-trading-permissions-77853153)). Ce n'est pas une confirmation que ce compte ou ces produits seront ouverts à l'utilisateur. La marge de 1 000 USD par MES utilisée dans QuantForge ne doit pas être présentée comme une cotation d'un courtier.

Pour les investisseurs particuliers de l'EEE, l'accès à certains ETF américains est restreint en l'absence de document d'informations clés ; [IBKR décrit cette restriction](https://www.interactivebrokers.com/support/faq/content/options-eea-uk-retail-clients-691845113). Un ETF UCITS accessible peut avoir des horaires, devises et coûts différents : sa présence chez un courtier doit être confirmée individuellement. La classification professionnelle ne doit pas être supposée et comporte des protections différentes.

### Suites proposées, sans connexion réelle

1. Obtenir les conditions applicables à un résident français pour un compte et un instrument précis : entité, autorisations, prix d'un aller-retour complet, données API, marge initiale et de maintien, change et minimum de compte. L'[AMF recommande de vérifier l'autorisation du prestataire](https://www.amf-france.org/fr/comment-verifier-les-autorisations-dun-acteur-une-societe-une-personne-un-produit). Aucun secret ni document personnel ne doit être transmis dans le dépôt.
2. Comparer **sur données de recherche autorisées et périodes déjà observées**, en gardant les sources et hypothèses séparées : MES existant, un scénario d'actions/ETF au comptant et, si une période autorisée et des données NES antérieures à la période finale sont disponibles, une étude NES distincte. Ne pas fabriquer un historique NES réel 2021–2023 à partir des prix ES ou MES. Si aucune période indépendante antérieure à 2026 n'existe, ne pas qualifier NES de validé ; 2026 reste fermée.
3. Privilégier d'abord des tests locaux ou paper, sans routage réel. Comparer de façon explicite coûts fixes mensuels, accès aux données, souplesse technique et charge de maintenance. Un compte de démonstration ou une simulation ne prouve ni le remplissage réel ni la rentabilité prospective.

## Financement

**Financement et règles — proposition de recherche**

État : étude documentaire, aucun compte connecté ni stratégie validée. Les prix et conditions ci-dessous sont indicatifs et doivent être confirmés auprès de chaque prestataire pour une résidence en France. Le capital personnel envisagé reste 2 000 EUR ; les données jusqu'en 2025 sont déjà exposées à la recherche et 2026 reste réservée.

| Critère | Compte personnel | Prop firm : exemple Phidias Fundamental 50K |
| --- | --- | --- |
| Fonds | Dépôt personnel, pertes et frais réels | 50 000 USD nominaux ; évaluation et CASH simulés, accès LIVE distinct |
| Risque | Marge, pertes, frais et conversion à vérifier auprès du courtier | Plancher initial indicatif 47 500 USD, remontant en fin de séance selon les gains réalisés ; franchissement possible en séance |
| Conditions | Capital, marge, accès et frais propres au courtier | Cible 4 000 USD et au moins trois jours en évaluation ; conditions de retraits et partage en CASH |
| Automatisation | Selon API, autorisations et conditions du courtier | Règles publiées défavorables aux bots autonomes ; semi-automatisation sous surveillance et ajustement manuel |

Sources : [offre Phidias](https://member.phidiaspropfirm.com/?_lang=en), [drawdown EOD](https://helpcenter.phidiaspropfirm.com/help/4-regles-du-end-of-day-eod), [règles](https://helpcenter.phidiaspropfirm.com/help/regles), [ancien contrat CASH](https://phidiaspropfirm.com/Contract-CASH-Phidias-Propfirm-Eng_2025.pdf). Obtenir les conditions écrites de l'offre exacte et de chaque phase avant engagement. Les règles et horaires publiés peuvent évoluer ou différer entre pages.

Le verrou actuel de QuantForge suit notamment une valeur incluant le latent et bloque les nouvelles entrées ; il ne modélise pas le plancher et la liquidation Phidias. Un éventuel modèle doit séparer solde, valeur, plancher, frais d'évaluation et resets, objectifs, calendrier, liquidation, contrats et retraits, avec tests aux frontières. La simulation ne prouverait pas la conformité contractuelle ni les fills réels.

### Comparaison courtiers à compléter

AMP est spécialisé futures ; sa marge intraday indicative peut réduire les fonds immobilisés mais accroît le levier possible et ne borne pas les pertes. Son [API Rithmic](https://faq.ampfutures.com/hc/en-us/articles/360060137993-Rithmic-Pricing) affiche 125 USD par mois, plus routage et données : ce tarif concerne cette connexion précise. [IBKR](https://www.interactivebrokers.com/docs/tws-api/doc/introduction) documente une API C# et offre plusieurs classes d'actifs ; données et frais de bourse restent à chiffrer. Comparer pour un même scénario MES : volume mensuel, aller-retour complet, données, API et plateforme, marges, conversion, résidence et protection. Aucune conclusion chiffrée ni sélection de courtier à ce stade.

Les résultats ICT existants sont des diagnostics historiques exploratoires courts, sous calendrier, coûts et exécution hypothétiques ; ils ne constituent ni validation prospective ni estimation de succès d'une évaluation.
