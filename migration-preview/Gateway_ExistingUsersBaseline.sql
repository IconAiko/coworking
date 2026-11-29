CREATE TABLE IF NOT EXISTS `__GatewayMigrationsHistory` (
    `MigrationId` varchar(150) NOT NULL,
    `ProductVersion` varchar(32) NOT NULL,
    PRIMARY KEY (`MigrationId`)
);

START TRANSACTION;
INSERT INTO `__GatewayMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261129140456_ExistingUsersBaseline', '10.0.15');

COMMIT;

