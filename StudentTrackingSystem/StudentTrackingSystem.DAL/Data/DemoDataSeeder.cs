using Microsoft.AspNetCore.Identity;
using StudentTrackingSystem.DAL.Data.Contexts;
using StudentTrackingSystem.DAL.Data.Models;
using StudentTrackingSystem.DAL.Models;

namespace StudentTrackingSystem.DAL.Data
{
    /// <summary>
    /// Synthetic school data for the demo profile: three grades, four subjects, four teachers,
    /// twenty students with parents, assignments, submissions, marks and attendance.
    /// Everything here is invented. It runs once, and only when the database has no grades yet.
    /// </summary>
    public static class DemoDataSeeder
    {
        private static readonly Random Rng = new Random(20261216);

        private static readonly string[] FirstNames =
        {
            "Ahmed", "Mona", "Youssef", "Salma", "Omar", "Hana", "Ali", "Nada", "Hassan", "Mariam",
            "Tarek", "Aya", "Khaled", "Dina", "Mostafa", "Farida", "Amr", "Sara", "Hossam", "Rana"
        };

        private static readonly string[] LastNames =
        {
            "Ibrahim", "Kamal", "Fahmy", "Nabil", "Rashad", "Sabry", "Zaki", "Helmy", "Abdelaziz", "Mostafa"
        };

        public static void Seed(AppDbContext db, string password)
        {
            if (db.Grades.Any())
                return;

            var hasher = new PasswordHasher<AppUser>();
            var today = DateTime.Today;

            // A demo administrator, so the seeded portal can be opened without any local configuration.
            var adminUser = NewUser("admin@demo.school", "Demo", "Administrator", hasher, password);
            db.Users.Add(adminUser);
            db.UserRoles.Add(new IdentityUserRole<string> { RoleId = Consts.Constants.AdminRoleId, UserId = adminUser.Id });

            var grade10 = new Grade { Name = "Grade 10" };
            var grade11 = new Grade { Name = "Grade 11" };
            var grade12 = new Grade { Name = "Grade 12" };
            db.Grades.AddRange(grade10, grade11, grade12);

            var math = new Subject { Name = "Mathematics", Grade = grade10 };
            var physics = new Subject { Name = "Physics", Grade = grade11 };
            var biology = new Subject { Name = "Biology", Grade = grade11 };
            var english = new Subject { Name = "English", Grade = grade12 };
            db.Subjects.AddRange(math, physics, biology, english);

            // Teachers: an account for signing in, and a directory row with the subject they teach.
            var teacherSeeds = new (string Name, string Email, string Gender, Subject Subject)[]
            {
                ("Sara Hassan", "sara.hassan@demo.school", "Female", math),
                ("Mahmoud Adel", "mahmoud.adel@demo.school", "Male", physics),
                ("Nour El-Sayed", "nour.elsayed@demo.school", "Female", biology),
                ("Karim Fathy", "karim.fathy@demo.school", "Male", english)
            };

            var teacherUsers = new List<AppUser>();
            for (var i = 0; i < teacherSeeds.Length; i++)
            {
                var seed = teacherSeeds[i];
                var parts = seed.Name.Split(' ');
                var user = NewUser(seed.Email, parts[0], parts[1], hasher, password);
                db.Users.Add(user);
                db.UserRoles.Add(new IdentityUserRole<string> { RoleId = Consts.Constants.TeatcherRoleId, UserId = user.Id });
                db.Teatchers.Add(new Teatcher
                {
                    FullName = seed.Name,
                    Email = seed.Email,
                    PhoneNumber = Phone(11 + i),
                    Gender = seed.Gender,
                    DateOfBirth = today.AddYears(-32 - i),
                    Subject = seed.Subject
                });
                teacherUsers.Add(user);
            }

            // Parents, two students each.
            var parents = new List<Parent>();
            for (var i = 0; i < 10; i++)
            {
                var parent = new Parent
                {
                    FullName = $"{FirstNames[(i + 5) % FirstNames.Length]} {LastNames[i]}",
                    EmailAddress = $"parent{i + 1}@demo.school",
                    PhoneNo = Phone(101 + i)
                };
                parents.Add(parent);
                db.Set<Parent>().Add(parent);
            }

            // Students.
            var gradeNames = new[] { grade10.Name, grade11.Name, grade12.Name };
            var students = new List<Student>();
            for (var i = 0; i < 20; i++)
            {
                var first = FirstNames[i];
                var last = LastNames[i % LastNames.Length];
                var email = $"student{i + 1}@demo.school";

                var user = NewUser(email, first, last, hasher, password);
                db.Users.Add(user);
                db.UserRoles.Add(new IdentityUserRole<string> { RoleId = Consts.Constants.StudentRoleId, UserId = user.Id });

                var student = new Student
                {
                    FullName = $"{first} {last}",
                    DateOfBirth = today.AddYears(-16).AddDays(-Rng.Next(0, 700)),
                    EmailAddress = email,
                    PhoneNo = Phone(201 + i),
                    Address = $"{Rng.Next(2, 60)} Nile Street, Cairo",
                    Grade = gradeNames[i % gradeNames.Length],
                    Gender = i % 2 == 0 ? "Male" : "Female",
                    Parent = parents[i / 2]
                };

                students.Add(student);
                db.Students.Add(student);
            }

            // Assignments.
            var assignmentSeeds = new (string Title, string Description, Subject Subject, int DueInDays, int TotalMarks)[]
            {
                ("Algebra worksheet 3", "Solve the attached exercises on quadratic equations and show your working.", math, -6, 20),
                ("Geometry project", "Build a small model that demonstrates the Pythagorean theorem.", math, 5, 30),
                ("Newton's laws lab report", "Write up the experiment from Tuesday's lab, with the measurements table.", physics, -3, 25),
                ("Electric circuits problem set", "Solve problems 1 to 12 from the chapter handout.", physics, 7, 15),
                ("Cell structure diagram", "Draw and label a plant cell and an animal cell.", biology, -10, 20),
                ("Essay: a book that changed my mind", "Six hundred words, typed, with one source.", english, 9, 25)
            };

            var assignments = new List<Assignment>();
            foreach (var seed in assignmentSeeds)
            {
                var teacherIndex = Array.FindIndex(teacherSeeds, t => t.Subject == seed.Subject);
                var assignment = new Assignment
                {
                    Title = seed.Title,
                    Description = seed.Description,
                    Grade = seed.Subject.Grade,
                    Subject = seed.Subject,
                    DueDate = today.AddDays(seed.DueInDays),
                    TotalMarks = seed.TotalMarks,
                    CreatedAt = today.AddDays(seed.DueInDays - 14),
                    TeacherId = teacherUsers[teacherIndex].Id
                };
                assignments.Add(assignment);
                db.Assignments.Add(assignment);
            }

            // Submissions: most students hand in the work that is already due, some are graded.
            foreach (var assignment in assignments)
            {
                var classmates = students.Where(s => s.Grade == assignment.Grade?.Name).ToList();
                foreach (var student in classmates)
                {
                    var submitted = Rng.NextDouble() < 0.8;
                    var submission = new StudentAssignment
                    {
                        Assignment = assignment,
                        StudentId = db.Users.Local.First(u => u.Email == student.EmailAddress).Id,
                        IsSubmitted = submitted,
                        SubmissionDate = submitted ? assignment.DueDate.AddDays(-Rng.Next(0, 3)).AddHours(Rng.Next(8, 21)) : null
                    };

                    if (submitted && assignment.DueDate < today && Rng.NextDouble() < 0.85)
                    {
                        submission.IsGraded = true;
                        submission.ObtainedMarks = (int)Math.Round(assignment.TotalMarks * (0.55 + Rng.NextDouble() * 0.45));
                    }

                    db.StudentAssignments.Add(submission);
                }
            }

            // Attendance for the last twelve school days.
            for (var day = 0; day < 12; day++)
            {
                var date = today.AddDays(-day);
                if (date.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday)
                    continue;

                foreach (var student in students)
                {
                    db.Attendances.Add(new Attendance
                    {
                        Student = student,
                        Date = date,
                        IsPresent = Rng.NextDouble() < 0.9
                    });
                }
            }

            db.SaveChanges();
        }

        private static AppUser NewUser(string email, string firstName, string lastName, PasswordHasher<AppUser> hasher, string password)
        {
            var user = new AppUser
            {
                Id = Guid.NewGuid().ToString("D"),
                UserName = email,
                NormalizedUserName = email.ToUpperInvariant(),
                Email = email,
                NormalizedEmail = email.ToUpperInvariant(),
                EmailConfirmed = true,
                FirstName = firstName,
                LastName = lastName,
                IsAgree = true,
                SecurityStamp = Guid.NewGuid().ToString("D"),
                ConcurrencyStamp = Guid.NewGuid().ToString("D")
            };

            user.PasswordHash = hasher.HashPassword(user, password);
            return user;
        }

        private static string Phone(int seed) => "010" + (10000000 + (seed * 7919) % 89999999).ToString("D8");
    }
}
