using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace BookingsService.Migrations
{
    public partial class DetachUsersToGateway : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Таблицу Users и её данные сохраняем. Убираем только внешний ключ.
            migrationBuilder.DropForeignKey(
                name: "FK_Bookings_Users_ClientId",
                table: "Bookings");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // При откате восстанавливаем связь, не пересоздавая Users.
            migrationBuilder.AddForeignKey(
                name: "FK_Bookings_Users_ClientId",
                table: "Bookings",
                column: "ClientId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
