-- Migration: Bo sung 4 cot thanh toan the/QR cho bang minimart_dev_order.payments (idempotent, khong mat du lieu)
-- Ngay: 2027-01-01
-- Lien quan commit: 748f9ea (feat(pos-reports): qr, card payment, cashier revenue stats and rbac)
-- Luu y: Chi dung cho schema da ton tai (OrderService dung EnsureCreated() nen khong tu them cot).

-- 1. CardLast4 (varchar(4) NULL)
SET @col_exists = (
    SELECT COUNT(*)
    FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_SCHEMA = 'minimart_dev_order'
      AND TABLE_NAME = 'payments'
      AND COLUMN_NAME = 'CardLast4'
);
SET @sql = IF(
    @col_exists = 0,
    'ALTER TABLE `minimart_dev_order`.`payments` ADD COLUMN `CardLast4` varchar(4) NULL',
    'SELECT "Column payments.CardLast4 already exists" AS Info'
);
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

-- 2. CardBrand (varchar(50) NULL)
SET @col_exists = (
    SELECT COUNT(*)
    FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_SCHEMA = 'minimart_dev_order'
      AND TABLE_NAME = 'payments'
      AND COLUMN_NAME = 'CardBrand'
);
SET @sql = IF(
    @col_exists = 0,
    'ALTER TABLE `minimart_dev_order`.`payments` ADD COLUMN `CardBrand` varchar(50) NULL',
    'SELECT "Column payments.CardBrand already exists" AS Info'
);
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

-- 3. ProviderCode (varchar(50) NULL)
SET @col_exists = (
    SELECT COUNT(*)
    FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_SCHEMA = 'minimart_dev_order'
      AND TABLE_NAME = 'payments'
      AND COLUMN_NAME = 'ProviderCode'
);
SET @sql = IF(
    @col_exists = 0,
    'ALTER TABLE `minimart_dev_order`.`payments` ADD COLUMN `ProviderCode` varchar(50) NULL',
    'SELECT "Column payments.ProviderCode already exists" AS Info'
);
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

-- 4. ConfirmedAt (datetime(6) NULL)
SET @col_exists = (
    SELECT COUNT(*)
    FROM INFORMATION_SCHEMA.COLUMNS
    WHERE TABLE_SCHEMA = 'minimart_dev_order'
      AND TABLE_NAME = 'payments'
      AND COLUMN_NAME = 'ConfirmedAt'
);
SET @sql = IF(
    @col_exists = 0,
    'ALTER TABLE `minimart_dev_order`.`payments` ADD COLUMN `ConfirmedAt` datetime(6) NULL',
    'SELECT "Column payments.ConfirmedAt already exists" AS Info'
);
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;
