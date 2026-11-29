START TRANSACTION;
ALTER TABLE `Bookings` DROP CONSTRAINT `FK_Bookings_Users_ClientId`;

INSERT INTO `__BookingsMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261129140447_DetachUsersToGateway', '10.0.15');

COMMIT;

