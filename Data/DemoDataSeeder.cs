using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StudentJournal.Models;

namespace StudentJournal.Data;

/// <summary>
/// Демонстрационные данные для разработки и защиты: группы, преподаватели, студенты,
/// занятия с начала учебного года, оценки и посещаемость. Запускается, только если групп ещё нет.
/// Пароли: преподаватели — Teacher123!, студенты — Student123!
/// </summary>
public static class DemoDataSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (await db.Groups.AnyAsync())
            return;

        var rnd = new Random(42);
        var hasher = new PasswordHasher<ApplicationUser>();
        var roles = await db.Roles.ToDictionaryAsync(r => r.Name!, r => r.Id);

        ApplicationUser NewUser(string email, string last, string first, string? middle, string password)
        {
            var u = new ApplicationUser
            {
                UserName = email, NormalizedUserName = email.ToUpperInvariant(),
                Email = email, NormalizedEmail = email.ToUpperInvariant(), EmailConfirmed = true,
                LastName = last, FirstName = first, MiddleName = middle,
                SecurityStamp = Guid.NewGuid().ToString("N"), ConcurrencyStamp = Guid.NewGuid().ToString(),
                LockoutEnabled = true
            };
            u.PasswordHash = hasher.HashPassword(u, password);
            return u;
        }

        // ---------- Преподаватели ----------
        var teacherData = new (string Last, string First, string Middle, string Position)[]
        {
            ("Акедилова", "Нагима", "Куанышевна", "Преподаватель спецдисциплин"),
            ("Ержанов", "Асхат", "Болатович", "Преподаватель информатики"),
            ("Ким", "Ольга", "Викторовна", "Преподаватель математики"),
            ("Сагинтаева", "Айгуль", "Маратовна", "Преподаватель английского языка"),
            ("Петренко", "Игорь", "Сергеевич", "Преподаватель электротехники"),
            ("Нурланова", "Динара", "Ериковна", "Преподаватель экономики"),
        };
        var teachers = new List<Teacher>();
        for (int i = 0; i < teacherData.Length; i++)
        {
            var t = teacherData[i];
            var user = NewUser($"teacher{i + 1}@kvptk.kz", t.Last, t.First, t.Middle, "Teacher123!");
            db.Users.Add(user);
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = user.Id, RoleId = roles[Roles.Teacher] });
            teachers.Add(new Teacher { User = user, Position = t.Position });
        }
        db.Teachers.AddRange(teachers);

        // ---------- Дисциплины ----------
        var subjects = new[]
        {
            "Веб-программирование", "Базы данных", "Математика",
            "Английский язык", "Электротехника", "Основы экономики"
        }.Select(n => new Subject { Name = n, TotalHours = 72 }).ToList();
        db.Subjects.AddRange(subjects);

        // ---------- Группы (куратор + 3 дисциплины) ----------
        var groupData = new (string Name, string Specialty, int Course, int Curator, int[] Subj, int[] Teach)[]
        {
            ("9-2-ПОИС-24", "Программное обеспечение информационных систем", 2, 0, new[] { 0, 1, 3 }, new[] { 0, 1, 3 }),
            ("9-1-ПОИС-24", "Программное обеспечение информационных систем", 2, 1, new[] { 0, 2, 3 }, new[] { 1, 2, 3 }),
            ("9-1-ВТ-23",   "Вычислительная техника и программное обеспечение", 3, 2, new[] { 1, 2, 4 }, new[] { 0, 2, 4 }),
            ("9-1-ЭС-24",   "Электроснабжение", 2, 4, new[] { 4, 2, 5 }, new[] { 4, 2, 5 }),
            ("11-1-ИС-25",  "Информационные системы", 1, 3, new[] { 0, 3, 5 }, new[] { 1, 3, 5 }),
        };

        string[] maleLast = { "Ахметов", "Беков", "Иванов", "Касымов", "Нурпеисов", "Омаров", "Смирнов", "Тулегенов", "Жумабаев", "Сериков", "Попов", "Абенов", "Ким", "Есимов" };
        string[] femaleLast = { "Ахметова", "Бекова", "Иванова", "Касымова", "Нурпеисова", "Омарова", "Смирнова", "Тулегенова", "Жумабаева", "Серикова", "Попова", "Абенова", "Ким", "Есимова" };
        string[] maleFirst = { "Арман", "Данияр", "Ерлан", "Тимур", "Алихан", "Максим", "Нурсултан", "Руслан", "Санжар", "Дмитрий", "Азамат", "Ильяс" };
        string[] femaleFirst = { "Айгерим", "Дана", "Камила", "Алина", "Мадина", "Анастасия", "Жания", "Аружан", "Виктория", "Томирис", "Сабина", "Карина" };

        var today = DateOnly.FromDateTime(DateTime.Today);
        var yearStart = new DateOnly(today.Month >= 9 ? today.Year : today.Year - 1, 9, 1);
        var academicYear = $"{yearStart.Year}-{yearStart.Year + 1}";

        int studentNo = 1;
        foreach (var gd in groupData)
        {
            var group = new Group { Name = gd.Name, Specialty = gd.Specialty, Course = gd.Course, Curator = teachers[gd.Curator] };
            db.Groups.Add(group);

            // Студенты с «профилем»: отличник / средний / слабый
            var students = new List<(Student S, double Attend, double GoodGrade)>();
            int count = rnd.Next(20, 28);
            for (int i = 0; i < count; i++)
            {
                bool male = rnd.Next(2) == 0;
                var last = male ? maleLast[rnd.Next(maleLast.Length)] : femaleLast[rnd.Next(femaleLast.Length)];
                var first = male ? maleFirst[rnd.Next(maleFirst.Length)] : femaleFirst[rnd.Next(femaleFirst.Length)];
                var user = NewUser($"student{studentNo}@kvptk.kz", last, first, null, "Student123!");
                db.Users.Add(user);
                db.UserRoles.Add(new IdentityUserRole<string> { UserId = user.Id, RoleId = roles[Roles.Student] });

                var roll = rnd.NextDouble();
                (double attend, double good) = roll switch
                {
                    < 0.25 => (0.97, 0.85), // отличник
                    < 0.85 => (0.92, 0.6),  // средний
                    _ => (0.70, 0.25)       // слабый — кандидат в зону риска
                };
                var student = new Student { User = user, Group = group, RecordBookNumber = $"{yearStart.Year % 100}{studentNo:0000}" };
                db.Students.Add(student);
                students.Add((student, attend, good));
                studentNo++;
            }

            // Нагрузка и занятия: каждая дисциплина 2 раза в неделю с начала года до сегодня
            for (int k = 0; k < gd.Subj.Length; k++)
            {
                var ta = new TeachingAssignment
                {
                    Teacher = teachers[gd.Teach[k]], Subject = subjects[gd.Subj[k]], Group = group,
                    AcademicYear = academicYear, Semester = 1
                };
                db.TeachingAssignments.Add(ta);

                var days = new[] { DayOfWeek.Monday + k, DayOfWeek.Thursday + (k % 2) }; // у каждой дисциплины свои дни
                for (var d = yearStart; d <= today; d = d.AddDays(1))
                {
                    if (!days.Contains(d.DayOfWeek)) continue;
                    var lesson = new Lesson
                    {
                        TeachingAssignment = ta, Date = d, PairNumber = k + 1,
                        Type = rnd.Next(4) == 0 ? LessonType.Practice : LessonType.Lecture
                    };
                    db.Lessons.Add(lesson);

                    foreach (var (s, attendP, goodP) in students)
                    {
                        var r = rnd.NextDouble();
                        var status = r < attendP ? (rnd.Next(15) == 0 ? AttendanceStatus.Late : AttendanceStatus.Present)
                                   : (rnd.Next(4) == 0 ? AttendanceStatus.ExcusedAbsent : AttendanceStatus.Absent);
                        db.Attendances.Add(new Attendance { Lesson = lesson, Student = s, Status = status });

                        if (status is AttendanceStatus.Present or AttendanceStatus.Late && rnd.NextDouble() < 0.35)
                        {
                            var g = rnd.NextDouble();
                            int value = g < goodP ? (rnd.Next(3) == 0 ? 4 : 5)
                                      : g < goodP + (1 - goodP) * 0.6 ? 4 - rnd.Next(2)
                                      : rnd.Next(2) == 0 ? 2 : 3;
                            db.Grades.Add(new Grade { Lesson = lesson, Student = s, Value = Math.Clamp(value, 2, 5) });
                        }
                    }
                }
            }
        }

        await db.SaveChangesAsync();

        // Кураторам — роль Curator
        foreach (var gd in groupData.Select(g => g.Curator).Distinct())
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = teachers[gd].UserId, RoleId = roles[Roles.Curator] });
        await db.SaveChangesAsync();
    }
}
