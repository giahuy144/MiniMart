-- Migration: Bo sung cot thieu va dong bo du lieu stocks (idempotent, khong mat du lieu)
-- Ngay: 2026-12-24

-- 1. Them cot AllowCashierSend vao minimart_dev_promotion.promotions (mac dinh 0 = khong cho thu ngan gui)
SET @col_exists = (
    SELECT COUNT(*)
    FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_SCHEMA = 'minimart_dev_promotion'
      AND TABLE_NAME = 'promotions'
      AND COLUMN_NAME = 'AllowCashierSend'
);
SET @sql = IF(
    @col_exists = 0,
    'ALTER TABLE `minimart_dev_promotion`.`promotions` ADD COLUMN `AllowCashierSend` tinyint(1) NOT NULL DEFAULT 0',
    'SELECT "Column promotions.AllowCashierSend already exists" AS Info'
);
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

-- 2. Them cac cot thieu vao minimart_dev_inventory.stocktransactions
SET @col_exists = (
    SELECT COUNT(*)
    FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_SCHEMA = 'minimart_dev_inventory'
      AND TABLE_NAME = 'stocktransactions'
      AND COLUMN_NAME = 'BatchId'
);
SET @sql = IF(
    @col_exists = 0,
    'ALTER TABLE `minimart_dev_inventory`.`stocktransactions` ADD COLUMN `BatchId` int NULL',
    'SELECT "Column stocktransactions.BatchId already exists" AS Info'
);
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

SET @col_exists = (
    SELECT COUNT(*)
    FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_SCHEMA = 'minimart_dev_inventory'
      AND TABLE_NAME = 'stocktransactions'
      AND COLUMN_NAME = 'Type'
);
SET @sql = IF(
    @col_exists = 0,
    'ALTER TABLE `minimart_dev_inventory`.`stocktransactions` ADD COLUMN `Type` int NOT NULL DEFAULT 0',
    'SELECT "Column stocktransactions.Type already exists" AS Info'
);
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

SET @col_exists = (
    SELECT COUNT(*)
    FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_SCHEMA = 'minimart_dev_inventory'
      AND TABLE_NAME = 'stocktransactions'
      AND COLUMN_NAME = 'ReferenceCode'
);
SET @sql = IF(
    @col_exists = 0,
    'ALTER TABLE `minimart_dev_inventory`.`stocktransactions` ADD COLUMN `ReferenceCode` varchar(100) NOT NULL DEFAULT ''''',
    'SELECT "Column stocktransactions.ReferenceCode already exists" AS Info'
);
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

SET @col_exists = (
    SELECT COUNT(*)
    FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_SCHEMA = 'minimart_dev_inventory'
      AND TABLE_NAME = 'stocktransactions'
      AND COLUMN_NAME = 'UnitCost'
);
SET @sql = IF(
    @col_exists = 0,
    'ALTER TABLE `minimart_dev_inventory`.`stocktransactions` ADD COLUMN `UnitCost` decimal(18,2) NOT NULL DEFAULT 0',
    'SELECT "Column stocktransactions.UnitCost already exists" AS Info'
);
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

SET @col_exists = (
    SELECT COUNT(*)
    FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_SCHEMA = 'minimart_dev_inventory'
      AND TABLE_NAME = 'stocktransactions'
      AND COLUMN_NAME = 'CreatedAt'
);
SET @sql = IF(
    @col_exists = 0,
    'ALTER TABLE `minimart_dev_inventory`.`stocktransactions` ADD COLUMN `CreatedAt` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6)',
    'SELECT "Column stocktransactions.CreatedAt already exists" AS Info'
);
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

-- 3. Them cac cot thieu vao minimart_dev_customer.CustomerInboxMessages
SET @col_exists = (
    SELECT COUNT(*)
    FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_SCHEMA = 'minimart_dev_customer'
      AND TABLE_NAME = 'CustomerInboxMessages'
      AND COLUMN_NAME = 'SenderUserId'
);
SET @sql = IF(
    @col_exists = 0,
    'ALTER TABLE `minimart_dev_customer`.`CustomerInboxMessages` ADD COLUMN `SenderUserId` varchar(100) NULL',
    'SELECT "Column CustomerInboxMessages.SenderUserId already exists" AS Info'
);
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

SET @col_exists = (
    SELECT COUNT(*)
    FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_SCHEMA = 'minimart_dev_customer'
      AND TABLE_NAME = 'CustomerInboxMessages'
      AND COLUMN_NAME = 'SenderName'
);
SET @sql = IF(
    @col_exists = 0,
    'ALTER TABLE `minimart_dev_customer`.`CustomerInboxMessages` ADD COLUMN `SenderName` varchar(150) NULL',
    'SELECT "Column CustomerInboxMessages.SenderName already exists" AS Info'
);
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

SET @col_exists = (
    SELECT COUNT(*)
    FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_SCHEMA = 'minimart_dev_customer'
      AND TABLE_NAME = 'CustomerInboxMessages'
      AND COLUMN_NAME = 'SenderRole'
);
SET @sql = IF(
    @col_exists = 0,
    'ALTER TABLE `minimart_dev_customer`.`CustomerInboxMessages` ADD COLUMN `SenderRole` varchar(50) NULL',
    'SELECT "Column CustomerInboxMessages.SenderRole already exists" AS Info'
);
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

-- 3. Bo sung dong con thieu trong minimart_dev_inventory.stocks cho tat ca san pham trong minimart_dev_product.products
INSERT INTO `minimart_dev_inventory`.`stocks` (`ProductId`, `ProductName`, `Barcode`, `Quantity`, `MinStockLevel`, `LastUpdated`)
SELECT p.`Id`, p.`Name`, p.`Barcode`, 50, 10, UTC_TIMESTAMP()
FROM `minimart_dev_product`.`products` p
WHERE NOT EXISTS (
    SELECT 1 FROM `minimart_dev_inventory`.`stocks` s WHERE s.`ProductId` = p.`Id`
);
