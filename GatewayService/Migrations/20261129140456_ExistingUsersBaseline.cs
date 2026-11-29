using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace GatewayService.Migrations
{
    // Начальная точка для существующей таблицы Users, не создание схемы на пустой БД.
    public partial class ExistingUsersBaseline : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Таблица и пользователи уже существуют. Меняется только история Gateway.
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Откат убирает запись из истории, но не таблицу Users и не её данные.
        }
    }
}
