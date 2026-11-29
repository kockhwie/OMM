-- =============================================================================
-- Crystal Ball Master Data Seed
-- Purpose : One-time SQL to:
--           1. Add US Country, Exchange, Markets, Sectors, and SubSectors
--           2. Map existing KLSE stocks (seeded by StockDataSeeder) to OMM Sector/SubSector
--           3. Insert major US stocks & ETFs mapped to OMM Sector/SubSector
--           4. Create initial company exposure mappings from stock subsectors
--           5. Sync PostgreSQL sequences so Admin CRUD inserts work cleanly
-- Safe     : Idempotent (ON CONFLICT DO NOTHING / WHERE NOT EXISTS) — safe to re-run.
-- Schema   : public (matches EF Core table mappings in ApplicationDbContext.cs)
-- Run on   : PostgreSQL (Render production or local staging)
-- Generated: 2026-11-25
--
-- Existing EF HasData seed (do NOT re-insert):
--   Country   Id=1  MY / Malaysia
--   Exchange  Id=1  BURSA / Bursa Malaysia
--   Market    Id=1  MAIN, Id=2 ACE, Id=3 LEAP
--   Sector    Id=1..13  (KLSE sectors)
--   SubSector Id=1..47  (KLSE subsectors)
-- =============================================================================

BEGIN;

-- ---------------------------------------------------------------------------
-- 1. COUNTRY — United States
-- ---------------------------------------------------------------------------
INSERT INTO public."Country"
    ("Id","CountryCode","CountryName_EN","CountryName_ZH_TW","CountryName_ZH_CN",
     "DefaultCurrencyCode","IsActive","IsDeleted","CreatedAt")
VALUES
    (2,'US','United States','美國','美国','USD',TRUE,FALSE,'2026-01-01 00:00:00+00')
ON CONFLICT ("Id") DO NOTHING;

-- ---------------------------------------------------------------------------
-- 2. EXCHANGE — US (NYSE + NASDAQ grouped under one OMM exchange entry)
-- ---------------------------------------------------------------------------
INSERT INTO public."Exchange"
    ("Id","CountryId","ExchangeCode","ExchangeName_EN","ExchangeName_ZH_TW","ExchangeName_ZH_CN",
     "IsActive","IsDeleted","CreatedAt")
VALUES
    (2,2,'US','US Equity Markets (NYSE / NASDAQ)','美國股市 (NYSE / NASDAQ)','美国股市 (NYSE / NASDAQ)',TRUE,FALSE,'2026-01-01 00:00:00+00')
ON CONFLICT ("Id") DO NOTHING;

-- ---------------------------------------------------------------------------
-- 3. MARKETS — NYSE and NASDAQ
-- ---------------------------------------------------------------------------
INSERT INTO public."Market"
    ("Id","ExchangeId","MarketCode","MarketName_EN","MarketName_ZH_TW","MarketName_ZH_CN",
     "IsActive","IsDeleted","CreatedAt")
VALUES
    (4,2,'NYSE','New York Stock Exchange','紐約證券交易所','纽约证券交易所',TRUE,FALSE,'2026-01-01 00:00:00+00'),
    (5,2,'NASDAQ','NASDAQ','納斯達克','纳斯达克',TRUE,FALSE,'2026-01-01 00:00:00+00')
ON CONFLICT ("Id") DO NOTHING;

-- ---------------------------------------------------------------------------
-- 4. SECTORS — US-specific (Id 14–20)
--    Shared sectors reuse existing KLSE IDs (1=Financial Services, 4=Technology,
--    6=Health Care, 10=Energy, 12=Transportation & Logistics, 13=Utilities).
-- ---------------------------------------------------------------------------
INSERT INTO public."Sector"
    ("Id","CountryId","SectorCode","SectorName_EN","SectorName_ZH_TW","SectorName_ZH_CN",
     "IsActive","IsDeleted","CreatedAt")
VALUES
    (14,2,'US-COMM-SVC','Communication Services','通訊服務','通讯服务',TRUE,FALSE,'2026-01-01 00:00:00+00'),
    (15,2,'US-DISC','Consumer Discretionary','非必需消費品','非必需消费品',TRUE,FALSE,'2026-01-01 00:00:00+00'),
    (16,2,'US-STAPLES','Consumer Staples','必需消費品','必需消费品',TRUE,FALSE,'2026-01-01 00:00:00+00'),
    (17,2,'US-MATERIALS','Materials','材料','材料',TRUE,FALSE,'2026-01-01 00:00:00+00'),
    (18,2,'US-REALESTATE','Real Estate','房地產','房地产',TRUE,FALSE,'2026-01-01 00:00:00+00'),
    (19,2,'US-AEROSPACE','Aerospace & Defence','航空航天與國防','航空航天与国防',TRUE,FALSE,'2026-01-01 00:00:00+00'),
    (20,2,'US-BIOTECH','Biotechnology','生物技術','生物技术',TRUE,FALSE,'2026-01-01 00:00:00+00')
ON CONFLICT ("Id") DO NOTHING;

-- ---------------------------------------------------------------------------
-- 5. SUBSECTORS — US-specific (Id 48–72)
-- ---------------------------------------------------------------------------
INSERT INTO public."SubSector"
    ("Id","SectorId","SubSectorCode","SubSectorName_EN","SubSectorName_ZH_TW","SubSectorName_ZH_CN",
     "IsActive","IsDeleted","CreatedAt")
VALUES
    -- Communication Services (SectorId=14)
    (48,14,'US-INTERNET','Internet & Interactive Media','互聯網與互動媒體','互联网与互动媒体',TRUE,FALSE,'2026-01-01 00:00:00+00'),
    (49,14,'US-STREAMING','Streaming & Entertainment','串流媒體與娛樂','流媒体与娱乐',TRUE,FALSE,'2026-01-01 00:00:00+00'),
    (50,14,'US-SOCIAL','Social Media','社交媒體','社交媒体',TRUE,FALSE,'2026-01-01 00:00:00+00'),
    (51,14,'US-WIRELESS','Wireless Telecommunications','無線通訊','无线通信',TRUE,FALSE,'2026-01-01 00:00:00+00'),
    -- Consumer Discretionary (SectorId=15)
    (52,15,'US-ECOMMERCE','E-Commerce & Online Retail','電子商務','电子商务',TRUE,FALSE,'2026-01-01 00:00:00+00'),
    (53,15,'US-AUTO-MFG','Automobile Manufacturing','汽車製造','汽车制造',TRUE,FALSE,'2026-01-01 00:00:00+00'),
    (54,15,'US-LUXURY','Luxury Goods & Apparel','奢侈品與服裝','奢侈品与服装',TRUE,FALSE,'2026-01-01 00:00:00+00'),
    (55,15,'US-RESTAURANT','Restaurants & Fast Food','餐飲','餐饮',TRUE,FALSE,'2026-01-01 00:00:00+00'),
    -- Consumer Staples (SectorId=16)
    (56,16,'US-FOOD-STAPLES','Food & Staples Retailing','食品零售','食品零售',TRUE,FALSE,'2026-01-01 00:00:00+00'),
    (57,16,'US-BEVERAGES','Beverages','飲料','饮料',TRUE,FALSE,'2026-01-01 00:00:00+00'),
    (58,16,'US-HOUSEHOLD-PRD','Household & Personal Products','家用及個人護理品','家用及个人护理品',TRUE,FALSE,'2026-01-01 00:00:00+00'),
    -- Technology (SectorId=4)
    (59,4,'US-CLOUD','Cloud Computing & Infrastructure','雲端運算與基礎設施','云计算与基础设施',TRUE,FALSE,'2026-01-01 00:00:00+00'),
    (60,4,'US-AI-INFRA','AI & Machine Learning Infrastructure','人工智慧基礎設施','人工智能基础设施',TRUE,FALSE,'2026-01-01 00:00:00+00'),
    (61,4,'US-PAYMENTS','Digital Payments & Fintech','數位支付與金融科技','数字支付与金融科技',TRUE,FALSE,'2026-01-01 00:00:00+00'),
    (62,4,'US-ENTERPRISE-SW','Enterprise Software','企業軟件','企业软件',TRUE,FALSE,'2026-01-01 00:00:00+00'),
    -- Financial Services (SectorId=1)
    (63,1,'US-INVESTMENT-BANK','Investment Banking & Brokerage','投資銀行與經紀','投资银行与经纪',TRUE,FALSE,'2026-01-01 00:00:00+00'),
    (64,1,'US-ASSET-MGMT','Asset Management','資產管理','资产管理',TRUE,FALSE,'2026-01-01 00:00:00+00'),
    (65,1,'US-CONSUMER-FIN','Consumer Finance & Credit','消費金融與信貸','消费金融与信贷',TRUE,FALSE,'2026-01-01 00:00:00+00'),
    -- Materials (SectorId=17)
    (66,17,'US-MINING','Mining & Metals','礦業與金屬','矿业与金属',TRUE,FALSE,'2026-01-01 00:00:00+00'),
    (67,17,'US-CHEMICALS-US','Specialty Chemicals','特種化工','特种化工',TRUE,FALSE,'2026-01-01 00:00:00+00'),
    -- Real Estate (SectorId=18)
    (68,18,'US-REIT-US','US REITs','美國房地產信託','美国房地产信托',TRUE,FALSE,'2026-01-01 00:00:00+00'),
    (69,18,'US-HOMEBUILDERS','Homebuilders & Property Dev','房屋建築','房屋建筑',TRUE,FALSE,'2026-01-01 00:00:00+00'),
    -- Aerospace & Defence (SectorId=19)
    (70,19,'US-DEFENCE-MFG','Defence Manufacturing','國防製造','国防制造',TRUE,FALSE,'2026-01-01 00:00:00+00'),
    (71,19,'US-SPACE','Space & Commercial Aviation','太空與民航','太空与民航',TRUE,FALSE,'2026-01-01 00:00:00+00'),
    -- Biotechnology (SectorId=20)
    (72,20,'US-BIOTECH-RD','Biotech R&D','生物技術研發','生物技术研发',TRUE,FALSE,'2026-01-01 00:00:00+00')
ON CONFLICT ("Id") DO NOTHING;

-- ---------------------------------------------------------------------------
-- 6. KLSE STOCKS — Update existing rows seeded by StockDataSeeder (klse-stocks.json)
--    All StockCodes below are verified against OMM.Public/wwwroot/data/klse-stocks.json.
-- ---------------------------------------------------------------------------
UPDATE public."Stock" AS s
SET
    "SectorId"    = v.sector_id,
    "SubSectorId" = v.subsector_id,
    "YahooSymbol" = v.stock_code || '.KL',
    "ModifiedAt"  = NOW()
FROM (VALUES
    -- Financial Services (SectorId=1)
    ('1155', 1, 1),   -- Maybank
    ('1023', 1, 1),   -- CIMB Group
    ('1295', 1, 1),   -- Public Bank
    ('5819', 1, 1),   -- Hong Leong Bank
    ('1066', 1, 1),   -- RHB Bank
    ('1015', 1, 1),   -- AMMB Holdings
    ('2488', 1, 1),   -- Alliance Bank Malaysia
    ('5185', 1, 1),   -- Affin Bank
    ('1163', 1, 2),   -- Allianz Malaysia (Insurance)
    ('1818', 1, 3),   -- Bursa Malaysia (Other Fin Svc)

    -- Consumer Products & Services (SectorId=2)
    ('4707', 2, 4),   -- Nestle Malaysia
    ('3026', 2, 4),   -- Dutch Lady
    ('7084', 2, 4),   -- QL Resources
    ('5296', 2, 5),   -- Mr D.I.Y. Group
    ('7052', 2, 5),   -- Padini Holdings
    ('5248', 2, 6),   -- Bermaz Auto
    ('3182', 2, 10),  -- Genting Berhad
    ('4715', 2, 10),  -- Genting Malaysia

    -- Industrial Products & Services (SectorId=3)
    ('8869', 3, 13),  -- Press Metal Aluminium
    ('5183', 3, 12),  -- Petronas Chemicals
    ('4731', 3, 14),  -- Scientex Berhad
    ('8125', 3, 14),  -- Scientex Packaging

    -- Technology (SectorId=4)
    ('0166', 4, 17),  -- Inari Amertron
    ('5005', 4, 17),  -- Unisem
    ('3867', 4, 17),  -- Malaysian Pacific Industries
    ('0097', 4, 17),  -- Vitrox Corporation
    ('0128', 4, 17),  -- Frontken Corporation
    ('7022', 4, 17),  -- Globetronics Technology
    ('0138', 4, 19),  -- My E.G. Services

    -- Telecommunications & Media (SectorId=5)
    ('6888', 5, 21),  -- Axiata Group
    ('6012', 5, 21),  -- Maxis Berhad
    ('4863', 5, 21),  -- Telekom Malaysia
    ('6947', 5, 21),  -- CelcomDigi

    -- Health Care (SectorId=6)
    ('5225', 6, 24),  -- IHH Healthcare
    ('5878', 6, 24),  -- KPJ Healthcare
    ('5168', 6, 26),  -- Hartalega Holdings
    ('7113', 6, 26),  -- Top Glove
    ('7153', 6, 26),  -- Kossan Rubber
    ('7106', 6, 26),  -- Supermax

    -- Property (SectorId=7)
    ('5249', 7, 27),  -- IOI Properties
    ('5211', 7, 27),  -- Sunway Berhad
    ('8664', 7, 27),  -- S P Setia
    ('8583', 7, 27),  -- Mah Sing Group
    ('5288', 7, 27),  -- Sime Darby Property

    -- REITs (SectorId=8)
    ('5176', 8, 30),  -- Sunway REIT

    -- Plantation (SectorId=9)
    ('1961', 9, 34),  -- IOI Corporation
    ('2445', 9, 35),  -- Kuala Lumpur Kepong
    ('5285', 9, 35),  -- SD Guthrie (formerly Sime Darby Plantation)

    -- Energy (SectorId=10)
    ('7293', 10, 36), -- Yinson Holdings
    ('3816', 10, 36), -- MISC Berhad
    ('7277', 10, 37), -- Dialog Group
    ('0215', 10, 38), -- Solarvest Holdings

    -- Construction (SectorId=11)
    ('5398', 11, 39), -- Gamuda
    ('3336', 11, 39), -- IJM Corporation
    ('9679', 11, 40), -- WCT Holdings
    ('5263', 11, 40), -- Sunway Construction

    -- Transportation & Logistics (SectorId=12)
    ('5246', 12, 43), -- Westports Holdings
    ('5099', 12, 44), -- Capital A
    ('5014', 12, 44), -- Malaysia Airports Holdings

    -- Utilities (SectorId=13)
    ('5347', 13, 46), -- Tenaga Nasional
    ('5264', 13, 46), -- Malakoff Corporation
    ('6033', 13, 47), -- Petronas Gas
    ('5209', 13, 47), -- Gas Malaysia
    ('5272', 13, 47)  -- Ranhill Utilities
) AS v(stock_code, sector_id, subsector_id)
WHERE s."StockCode" = v.stock_code
  AND s."Currency"  = 'MYR'
  AND s."IsDeleted" = FALSE;

-- ---------------------------------------------------------------------------
-- 7. US STOCKS & ETFs (MarketId=4 NYSE, MarketId=5 NASDAQ)
--    Uses WHERE NOT EXISTS on (StockCode, Currency) so auto-generated Id never
--    collides with existing KLSE rows.
-- ---------------------------------------------------------------------------
INSERT INTO public."Stock"
    ("StockCode","ShortName_EN","MarketId","SectorId","SubSectorId",
     "Currency","YahooSymbol","RicCode","ShariahCompliant","IsActive","IsDeleted","CreatedAt")
SELECT
    v.stock_code, v.short_name, v.market_id, v.sector_id, v.subsector_id,
    'USD', v.stock_code, v.ric_code, FALSE, TRUE, FALSE, '2026-01-01 00:00:00+00'
FROM (VALUES
    -- Technology — Semiconductors & Hardware (SectorId=4)
    ('AAPL',  'Apple Inc.',                    5, 4,  20, 'AAPL.O'),
    ('MSFT',  'Microsoft Corp.',               5, 4,  62, 'MSFT.O'),
    ('NVDA',  'NVIDIA Corp.',                  5, 4,  17, 'NVDA.O'),
    ('AVGO',  'Broadcom Inc.',                 5, 4,  17, 'AVGO.O'),
    ('AMD',   'Advanced Micro Devices',        5, 4,  17, 'AMD.O'),
    ('INTC',  'Intel Corp.',                   5, 4,  17, 'INTC.O'),
    ('QCOM',  'Qualcomm Inc.',                 5, 4,  17, 'QCOM.O'),
    ('TSM',   'Taiwan Semiconductor ADR',      4, 4,  17, 'TSM.N'),
    ('AMAT',  'Applied Materials',             5, 4,  17, 'AMAT.O'),
    ('LRCX',  'Lam Research',                  5, 4,  17, 'LRCX.O'),
    ('KLAC',  'KLA Corp.',                     5, 4,  17, 'KLAC.O'),
    ('ASML',  'ASML Holding ADR',              5, 4,  17, 'ASML.O'),
    ('MU',    'Micron Technology',             5, 4,  17, 'MU.O'),

    -- Cloud / Enterprise Software / AI Infra (SectorId=4)
    ('AMZN',  'Amazon.com Inc.',               5, 4,  59, 'AMZN.O'),
    ('CRM',   'Salesforce Inc.',               4, 4,  62, 'CRM.N'),
    ('ORCL',  'Oracle Corp.',                  4, 4,  62, 'ORCL.N'),
    ('SAP',   'SAP SE ADR',                    4, 4,  62, 'SAP.N'),
    ('NOW',   'ServiceNow Inc.',               4, 4,  62, 'NOW.N'),
    ('SNOW',  'Snowflake Inc.',                4, 4,  59, 'SNOW.N'),
    ('PLTR',  'Palantir Technologies',         4, 4,  60, 'PLTR.N'),
    ('SHOP',  'Shopify Inc.',                  4, 4,  62, 'SHOP.N'),

    -- Communication Services (SectorId=14)
    ('GOOGL', 'Alphabet Inc. (A)',             5, 14, 48, 'GOOGL.O'),
    ('GOOG',  'Alphabet Inc. (C)',             5, 14, 48, 'GOOG.O'),
    ('META',  'Meta Platforms',                5, 14, 50, 'META.O'),
    ('NFLX',  'Netflix Inc.',                  5, 14, 49, 'NFLX.O'),
    ('DIS',   'Walt Disney Co.',               4, 14, 49, 'DIS.N'),
    ('T',     'AT&T Inc.',                     4, 14, 51, 'T.N'),
    ('VZ',    'Verizon Communications',        4, 14, 51, 'VZ.N'),
    ('TMUS',  'T-Mobile US',                   5, 14, 51, 'TMUS.O'),
    ('SNAP',  'Snap Inc.',                     4, 14, 50, 'SNAP.N'),
    ('PINS',  'Pinterest Inc.',                4, 14, 50, 'PINS.N'),
    ('SPOT',  'Spotify Technology',            4, 14, 49, 'SPOT.N'),
    ('RBLX',  'Roblox Corp.',                  4, 14, 49, 'RBLX.N'),

    -- Consumer Discretionary (SectorId=15)
    ('TSLA',  'Tesla Inc.',                    5, 15, 53, 'TSLA.O'),
    ('GM',    'General Motors',                4, 15, 53, 'GM.N'),
    ('F',     'Ford Motor Co.',                4, 15, 53, 'F.N'),
    ('RIVN',  'Rivian Automotive',             5, 15, 53, 'RIVN.O'),
    ('NIO',   'NIO Inc. ADR',                  4, 15, 53, 'NIO.N'),
    ('BABA',  'Alibaba Group ADR',             4, 15, 52, 'BABA.N'),
    ('JD',    'JD.com ADR',                    5, 15, 52, 'JD.O'),
    ('EBAY',  'eBay Inc.',                     5, 15, 52, 'EBAY.O'),
    ('HD',    'Home Depot',                    4, 15, 52, 'HD.N'),
    ('MCD',   'McDonald''s Corp.',             4, 15, 55, 'MCD.N'),
    ('SBUX',  'Starbucks Corp.',               5, 15, 55, 'SBUX.O'),
    ('NKE',   'Nike Inc.',                     4, 15, 54, 'NKE.N'),

    -- Consumer Staples (SectorId=16)
    ('PG',    'Procter & Gamble',              4, 16, 58, 'PG.N'),
    ('KO',    'Coca-Cola Co.',                 4, 16, 57, 'KO.N'),
    ('PEP',   'PepsiCo Inc.',                  5, 16, 57, 'PEP.O'),
    ('PM',    'Philip Morris Intl',            4, 16, 58, 'PM.N'),
    ('MO',    'Altria Group',                  4, 16, 58, 'MO.N'),
    ('WMT',   'Walmart Inc.',                  4, 16, 56, 'WMT.N'),
    ('COST',  'Costco Wholesale',              5, 16, 56, 'COST.O'),
    ('TGT',   'Target Corp.',                  4, 16, 56, 'TGT.N'),
    ('MDLZ',  'Mondelez Intl',                 5, 16, 57, 'MDLZ.O'),
    ('CL',    'Colgate-Palmolive',             4, 16, 58, 'CL.N'),

    -- Financial Services & Payments (SectorId=1 & 4)
    ('JPM',   'JPMorgan Chase',                4, 1,  63, 'JPM.N'),
    ('BAC',   'Bank of America',               4, 1,  63, 'BAC.N'),
    ('WFC',   'Wells Fargo',                   4, 1,  63, 'WFC.N'),
    ('GS',    'Goldman Sachs',                 4, 1,  63, 'GS.N'),
    ('MS',    'Morgan Stanley',                4, 1,  63, 'MS.N'),
    ('C',     'Citigroup Inc.',                4, 1,  63, 'C.N'),
    ('BLK',   'BlackRock Inc.',                4, 1,  64, 'BLK.N'),
    ('BRK-B', 'Berkshire Hathaway B',          4, 1,  64, 'BRKb.N'),
    ('AXP',   'American Express',              4, 1,  65, 'AXP.N'),
    ('V',     'Visa Inc.',                     4, 4,  61, 'V.N'),
    ('MA',    'Mastercard Inc.',               4, 4,  61, 'MA.N'),
    ('PYPL',  'PayPal Holdings',               5, 4,  61, 'PYPL.O'),
    ('SQ',    'Block Inc.',                    4, 4,  61, 'SQ.N'),

    -- Health Care & Biotech (SectorId=6 & 20)
    ('JNJ',   'Johnson & Johnson',             4, 6,  25, 'JNJ.N'),
    ('LLY',   'Eli Lilly & Co.',               4, 6,  25, 'LLY.N'),
    ('MRK',   'Merck & Co.',                   4, 6,  25, 'MRK.N'),
    ('PFE',   'Pfizer Inc.',                   4, 6,  25, 'PFE.N'),
    ('ABBV',  'AbbVie Inc.',                   4, 6,  25, 'ABBV.N'),
    ('AMGN',  'Amgen Inc.',                    5, 6,  25, 'AMGN.O'),
    ('GILD',  'Gilead Sciences',               5, 6,  25, 'GILD.O'),
    ('UNH',   'UnitedHealth Group',            4, 6,  24, 'UNH.N'),
    ('CVS',   'CVS Health Corp.',              4, 6,  24, 'CVS.N'),
    ('ISRG',  'Intuitive Surgical',            5, 6,  26, 'ISRG.O'),
    ('MDT',   'Medtronic',                     4, 6,  26, 'MDT.N'),
    ('MRNA',  'Moderna Inc.',                  5, 20, 72, 'MRNA.O'),
    ('BNTX',  'BioNTech SE ADR',               5, 20, 72, 'BNTX.O'),
    ('REGN',  'Regeneron Pharma',              5, 20, 72, 'REGN.O'),

    -- Energy (SectorId=10)
    ('XOM',   'Exxon Mobil Corp.',             4, 10, 36, 'XOM.N'),
    ('CVX',   'Chevron Corp.',                 4, 10, 36, 'CVX.N'),
    ('COP',   'ConocoPhillips',                4, 10, 36, 'COP.N'),
    ('SLB',   'SLB (Schlumberger)',            4, 10, 37, 'SLB.N'),
    ('NEE',   'NextEra Energy',                4, 10, 38, 'NEE.N'),
    ('ENPH',  'Enphase Energy',                5, 10, 38, 'ENPH.O'),
    ('FSLR',  'First Solar',                   5, 10, 38, 'FSLR.O'),

    -- Aerospace & Defence (SectorId=19)
    ('RTX',   'RTX Corp.',                     4, 19, 70, 'RTX.N'),
    ('LMT',   'Lockheed Martin',               4, 19, 70, 'LMT.N'),
    ('NOC',   'Northrop Grumman',              4, 19, 70, 'NOC.N'),
    ('GD',    'General Dynamics',              4, 19, 70, 'GD.N'),
    ('HII',   'Huntington Ingalls',            4, 19, 70, 'HII.N'),
    ('BA',    'Boeing Co.',                    4, 19, 71, 'BA.N'),
    ('SPCE',  'Virgin Galactic',               4, 19, 71, 'SPCE.N'),

    -- Transportation & Logistics (SectorId=12)
    ('FDX',   'FedEx Corp.',                   4, 12, 42, 'FDX.N'),
    ('UPS',   'United Parcel Service',         4, 12, 42, 'UPS.N'),
    ('DAL',   'Delta Air Lines',               4, 12, 44, 'DAL.N'),
    ('UAL',   'United Airlines',               5, 12, 44, 'UAL.O'),
    ('AAL',   'American Airlines',             5, 12, 44, 'AAL.O'),

    -- Utilities (SectorId=13)
    ('DUK',   'Duke Energy',                   4, 13, 46, 'DUK.N'),
    ('SO',    'Southern Co.',                  4, 13, 46, 'SO.N'),
    ('D',     'Dominion Energy',               4, 13, 46, 'D.N'),

    -- Real Estate (SectorId=18)
    ('AMT',   'American Tower REIT',           4, 18, 68, 'AMT.N'),
    ('PLD',   'Prologis REIT',                 4, 18, 68, 'PLD.N'),
    ('CCI',   'Crown Castle REIT',             4, 18, 68, 'CCI.N'),
    ('DHI',   'D.R. Horton',                   4, 18, 69, 'DHI.N'),
    ('LEN',   'Lennar Corp.',                  4, 18, 69, 'LEN.N'),

    -- Materials (SectorId=17)
    ('LIN',   'Linde plc',                     4, 17, 67, 'LIN.N'),
    ('APD',   'Air Products & Chemicals',      4, 17, 67, 'APD.N'),
    ('NEM',   'Newmont Corp.',                 4, 17, 66, 'NEM.N'),
    ('FCX',   'Freeport-McMoRan',              4, 17, 66, 'FCX.N'),
    ('AA',    'Alcoa Corp.',                   4, 17, 66, 'AA.N'),

    -- Broad & Sector ETFs
    ('GLD',   'SPDR Gold Shares ETF',          4, 17, 66, 'GLD.P'),
    ('USO',   'United States Oil Fund',        4, 10, 36, 'USO.P'),
    ('QQQ',   'Invesco QQQ Trust ETF',         5, 4,  60, 'QQQ.O'),
    ('SPY',   'SPDR S&P 500 ETF',              4, 4,  60, 'SPY.P'),
    ('VTI',   'Vanguard Total Market ETF',     4, 4,  60, 'VTI.P'),
    ('XLF',   'Financial Select Sector ETF',   4, 1,  63, 'XLF.P'),
    ('XLE',   'Energy Select Sector ETF',      4, 10, 36, 'XLE.P'),
    ('XLK',   'Technology Select Sector ETF',  4, 4,  60, 'XLK.P'),
    ('XLV',   'Healthcare Select Sector ETF',  4, 6,  24, 'XLV.P')
) AS v(stock_code, short_name, market_id, sector_id, subsector_id, ric_code)
WHERE NOT EXISTS (
    SELECT 1
    FROM public."Stock" s
    WHERE s."StockCode" = v.stock_code
      AND s."Currency"  = 'USD'
      AND s."IsDeleted" = FALSE
);

-- ---------------------------------------------------------------------------
-- 8. COMPANY EXPOSURE MAPPINGS — initial business-theme mappings
--     Theme codes are based on the stock's OMM subsector, falling back to sector.
--     Admins can add additional scenario themes and adjust relevance scores.
-- ---------------------------------------------------------------------------
INSERT INTO public.crystal_ball_stock_sector_mappings
    (mapping_id, stock_id, scenario_theme, sector_id, subsector_id, relevance_score,
     is_active, is_deleted, created_at)
SELECT
    gen_random_uuid(),
    s."Id",
    UPPER(COALESCE(NULLIF(ss."SubSectorCode", ''), sector."SectorCode")),
    s."SectorId",
    s."SubSectorId",
    1.000,
    TRUE,
    FALSE,
    CURRENT_TIMESTAMP
FROM public."Stock" s
JOIN public."Sector" sector ON sector."Id" = s."SectorId"
LEFT JOIN public."SubSector" ss
    ON ss."Id" = s."SubSectorId"
   AND ss."SectorId" = s."SectorId"
WHERE s."IsActive" = TRUE
  AND s."IsDeleted" = FALSE
  AND s."SectorId" IS NOT NULL
  AND NOT EXISTS (
      SELECT 1
      FROM public.crystal_ball_stock_sector_mappings existing
      WHERE existing.stock_id = s."Id"
        AND existing.scenario_theme = UPPER(COALESCE(NULLIF(ss."SubSectorCode", ''), sector."SectorCode"))
        AND existing.is_deleted = FALSE
  );

-- ---------------------------------------------------------------------------
-- 9. SYNC POSTGRESQL SEQUENCES (prevents duplicate key errors on Admin INSERT)
-- ---------------------------------------------------------------------------
SELECT setval(pg_get_serial_sequence('public."Country"',   'Id'), COALESCE((SELECT MAX("Id") FROM public."Country"),   1), true);
SELECT setval(pg_get_serial_sequence('public."Exchange"',  'Id'), COALESCE((SELECT MAX("Id") FROM public."Exchange"),  1), true);
SELECT setval(pg_get_serial_sequence('public."Market"',    'Id'), COALESCE((SELECT MAX("Id") FROM public."Market"),    1), true);
SELECT setval(pg_get_serial_sequence('public."Sector"',    'Id'), COALESCE((SELECT MAX("Id") FROM public."Sector"),    1), true);
SELECT setval(pg_get_serial_sequence('public."SubSector"', 'Id'), COALESCE((SELECT MAX("Id") FROM public."SubSector"), 1), true);
SELECT setval(pg_get_serial_sequence('public."Stock"',     'Id'), COALESCE((SELECT MAX("Id") FROM public."Stock"),     1), true);

-- ---------------------------------------------------------------------------
-- 10. VERIFY
-- ---------------------------------------------------------------------------
SELECT 'Country'   AS tbl, COUNT(*) FROM public."Country"   WHERE "IsDeleted"=FALSE
UNION ALL
SELECT 'Exchange',          COUNT(*) FROM public."Exchange"  WHERE "IsDeleted"=FALSE
UNION ALL
SELECT 'Market',            COUNT(*) FROM public."Market"    WHERE "IsDeleted"=FALSE
UNION ALL
SELECT 'Sector',            COUNT(*) FROM public."Sector"    WHERE "IsDeleted"=FALSE
UNION ALL
SELECT 'SubSector',         COUNT(*) FROM public."SubSector" WHERE "IsDeleted"=FALSE
UNION ALL
SELECT 'Stock',             COUNT(*) FROM public."Stock"     WHERE "IsDeleted"=FALSE
UNION ALL
SELECT 'CompanyExposureMapping', COUNT(*) FROM public.crystal_ball_stock_sector_mappings WHERE is_deleted=FALSE;

COMMIT;
