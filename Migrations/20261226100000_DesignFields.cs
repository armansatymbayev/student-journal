using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using StudentJournal.Data;

#nullable disable

namespace StudentJournal.Migrations;

/// <summary>Поля, которые есть на макетах: только новые колонки, существующие данные не меняются.</summary>
[DbContext(typeof(AppDbContext))]
[Migration("20261226100000_DesignFields")]
public partial class DesignFields : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(name: "LeadTeacherId", table: "Subjects", type: "integer", nullable: true);
        migrationBuilder.AddColumn<DateTime>(name: "LastLoginAt", table: "AspNetUsers", type: "timestamp with time zone", nullable: true);
        migrationBuilder.AddColumn<bool>(name: "NotifyLessons", table: "AspNetUsers", type: "boolean", nullable: false, defaultValue: true);
        migrationBuilder.AddColumn<bool>(name: "NotifyGrades", table: "AspNetUsers", type: "boolean", nullable: false, defaultValue: true);
        migrationBuilder.AddColumn<bool>(name: "NotifyAbsences", table: "AspNetUsers", type: "boolean", nullable: false, defaultValue: true);
        migrationBuilder.AddColumn<string>(name: "Department", table: "Teachers", type: "character varying(150)", nullable: true, maxLength: 150);
        migrationBuilder.AddColumn<bool>(name: "OnLeave", table: "Teachers", type: "boolean", nullable: false, defaultValue: false);
        migrationBuilder.AddColumn<string>(name: "Code", table: "Subjects", type: "character varying(20)", nullable: true, maxLength: 20);
        migrationBuilder.AddColumn<string>(name: "Specialty", table: "Subjects", type: "character varying(200)", nullable: true, maxLength: 200);
        migrationBuilder.AddColumn<int>(name: "ControlType", table: "Subjects", type: "integer", nullable: false, defaultValue: 0);
        migrationBuilder.AddColumn<bool>(name: "IsArchived", table: "Subjects", type: "boolean", nullable: false, defaultValue: false);
        migrationBuilder.AddColumn<int>(name: "EnrollmentYear", table: "Groups", type: "integer", nullable: true);
        migrationBuilder.AddColumn<int>(name: "Capacity", table: "Groups", type: "integer", nullable: true);
        migrationBuilder.AddColumn<DateOnly>(name: "EnrolledAt", table: "Students", type: "date", nullable: true);
        migrationBuilder.AddColumn<string>(name: "CuratorComment", table: "Students", type: "character varying(1000)", nullable: true, maxLength: 1000);
        migrationBuilder.AddColumn<DateTime>(name: "CuratorTakenAt", table: "Students", type: "timestamp with time zone", nullable: true);
        migrationBuilder.AddColumn<string>(name: "Room", table: "Lessons", type: "character varying(20)", nullable: true, maxLength: 20);
        migrationBuilder.AddColumn<string>(name: "Document", table: "Attendances", type: "character varying(100)", nullable: true, maxLength: 100);
        migrationBuilder.AddColumn<int>(name: "LoadType", table: "TeachingAssignments", type: "integer", nullable: false, defaultValue: 0);
        migrationBuilder.AddColumn<int>(name: "Hours", table: "TeachingAssignments", type: "integer", nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "LeadTeacherId", table: "Subjects");
        migrationBuilder.DropColumn(name: "LastLoginAt", table: "AspNetUsers");
        migrationBuilder.DropColumn(name: "NotifyLessons", table: "AspNetUsers");
        migrationBuilder.DropColumn(name: "NotifyGrades", table: "AspNetUsers");
        migrationBuilder.DropColumn(name: "NotifyAbsences", table: "AspNetUsers");
        migrationBuilder.DropColumn(name: "Department", table: "Teachers");
        migrationBuilder.DropColumn(name: "OnLeave", table: "Teachers");
        migrationBuilder.DropColumn(name: "Code", table: "Subjects");
        migrationBuilder.DropColumn(name: "Specialty", table: "Subjects");
        migrationBuilder.DropColumn(name: "ControlType", table: "Subjects");
        migrationBuilder.DropColumn(name: "IsArchived", table: "Subjects");
        migrationBuilder.DropColumn(name: "EnrollmentYear", table: "Groups");
        migrationBuilder.DropColumn(name: "Capacity", table: "Groups");
        migrationBuilder.DropColumn(name: "EnrolledAt", table: "Students");
        migrationBuilder.DropColumn(name: "CuratorComment", table: "Students");
        migrationBuilder.DropColumn(name: "CuratorTakenAt", table: "Students");
        migrationBuilder.DropColumn(name: "Room", table: "Lessons");
        migrationBuilder.DropColumn(name: "Document", table: "Attendances");
        migrationBuilder.DropColumn(name: "LoadType", table: "TeachingAssignments");
        migrationBuilder.DropColumn(name: "Hours", table: "TeachingAssignments");
    }
}
