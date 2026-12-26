using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using StudentJournal.Data;

#nullable disable

namespace StudentJournal.Migrations;

/// <summary>Период расчёта зоны риска. Новая колонка, по умолчанию — текущий месяц, как раньше.</summary>
[DbContext(typeof(AppDbContext))]
[Migration("20261226130000_RiskPeriod")]
public partial class RiskPeriodColumn : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AddColumn<int>(name: "Period", table: "RiskSettings", type: "integer", nullable: false, defaultValue: 0);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropColumn(name: "Period", table: "RiskSettings");
}
