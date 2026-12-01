# StudentJournal: ИС учёта успеваемости и посещаемости студентов

ASP.NET Core 10 (MVC) + Entity Framework Core + PostgreSQL. Роли: Администратор, Преподаватель, Куратор, Студент.

## Локальный запуск
1. Поставь PostgreSQL (например Postgres.app) и .NET SDK 10.
2. Создай `appsettings.Development.json` (он в .gitignore) по образцу:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=student_journal;Username=postgres;Password=postgres"
  },
  "SeedAdmin": { "Email": "admin@kvptk.kz", "Password": "Admin123!", "LastName": "Администратор", "FirstName": "Системный" }
}
```
3. `dotnet run` (или `dotnet watch run`). Миграции применяются сами, в Development заливаются демо-данные.

Демо-входы: `admin@kvptk.kz` / `Admin123!`, `teacher1@kvptk.kz` / `Teacher123!`, `student1@kvptk.kz` / `Student123!`.

## Хостинг (Render)
Репозиторий содержит `Dockerfile` и `render.yaml`. В Render: New → Blueprint → выбрать репозиторий.
Пароль администратора (`SeedAdmin__Password`) задаётся в панели Render. Демо-данные включаются переменной `SeedDemoData=true`.
