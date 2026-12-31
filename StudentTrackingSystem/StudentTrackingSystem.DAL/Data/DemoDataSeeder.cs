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
            // Nothing is dated in the future: a submission happens on or before the deadline, and never later than now.
            foreach (var assignment in assignments)
            {
                var classmates = students.Where(s => s.Grade == assignment.Grade?.Name).ToList();
                foreach (var student in classmates)
                {
                    // The first student is the one the demo signs in as, so their record is complete and marked.
                    var isDemoStudent = student == students[0];
                    var submitted = isDemoStudent || Rng.NextDouble() < 0.8;
                    var deadline = assignment.DueDate.Date < today ? assignment.DueDate.Date : today;
                    var submittedAt = deadline.AddDays(-Rng.Next(0, 3)).AddHours(Rng.Next(8, 21));
                    if (submittedAt > DateTime.Now)
                        submittedAt = DateTime.Now.AddHours(-Rng.Next(1, 6));

                    var submission = new StudentAssignment
                    {
                        Assignment = assignment,
                        StudentId = db.Users.Local.First(u => u.Email == student.EmailAddress).Id,
                        IsSubmitted = submitted,
                        SubmissionDate = submitted ? submittedAt : null
                    };

                    if (submitted && assignment.DueDate < today && (isDemoStudent || Rng.NextDouble() < 0.85))
                    {
                        submission.IsGraded = true;
                        var share = isDemoStudent ? 0.75 + Rng.NextDouble() * 0.2 : 0.55 + Rng.NextDouble() * 0.45;
                        submission.ObtainedMarks = (int)Math.Round(assignment.TotalMarks * share);
                    }

                    db.StudentAssignments.Add(submission);
                }
            }

            // Attendance for the last twelve school days. Each day gets its own rate so the daily chart has
            // shape: a plausible spread around the school's average, with the odd worse day.
            for (var day = 0; day < 12; day++)
            {
                var date = today.AddDays(-day);
                if (date.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday)
                    continue;

                var dayRate = day % 5 == 4 ? 0.66 + Rng.NextDouble() * 0.08 : 0.78 + Rng.NextDouble() * 0.18;

                foreach (var student in students)
                {
                    db.Attendances.Add(new Attendance
                    {
                        Student = student,
                        Date = date,
                        IsPresent = Rng.NextDouble() < dayRate
                    });
                }
            }

            // Two quizzes, so the quiz area of the portal has something real to show: one open now,
            // one that has closed, with questions and a few marked submissions.
            var quizOpen = new Quiz
            {
                Name = "Quadratic equations check",
                Grade = grade10,
                Subject = math,
                TotalMarks = 10,
                StartTime = today.AddDays(-1).AddHours(9),
                EndTime = today.AddDays(4).AddHours(18),
                IsActive = true,
                TeacherId = teacherUsers[0].Id,
                CreatedAt = today.AddDays(-3)
            };
            var quizClosed = new Quiz
            {
                Name = "Newton's laws short quiz",
                Grade = grade11,
                Subject = physics,
                TotalMarks = 10,
                StartTime = today.AddDays(-9).AddHours(9),
                EndTime = today.AddDays(-6).AddHours(18),
                IsActive = false,
                TeacherId = teacherUsers[1].Id,
                CreatedAt = today.AddDays(-11)
            };
            db.Quizzes.AddRange(quizOpen, quizClosed);

            var questions = new List<QuizQuestion>
            {
                new QuizQuestion
                {
                    Quiz = quizOpen, QuestionType = QuestionType.MultipleChoice,
                    QuestionText = "Which of these is a quadratic equation?",
                    Option1 = "2x + 3 = 0", Option2 = "x^2 - 5x + 6 = 0", Option3 = "1/x = 4", Option4 = "sin x = 0",
                    CorrectOption = 2
                },
                new QuizQuestion
                {
                    Quiz = quizOpen, QuestionType = QuestionType.MultipleChoice,
                    QuestionText = "What is the discriminant of x^2 - 5x + 6 = 0?",
                    Option1 = "1", Option2 = "-1", Option3 = "25", Option4 = "49",
                    CorrectOption = 1
                },
                new QuizQuestion
                {
                    Quiz = quizOpen, QuestionType = QuestionType.Essay,
                    QuestionText = "Explain, in two or three sentences, why a quadratic can have no real roots."
                },
                new QuizQuestion
                {
                    Quiz = quizClosed, QuestionType = QuestionType.MultipleChoice,
                    QuestionText = "A body stays at rest unless a force acts on it. Which law is that?",
                    Option1 = "First", Option2 = "Second", Option3 = "Third", Option4 = "None of them",
                    CorrectOption = 1
                }
            };
            db.QuizQuestions.AddRange(questions);

            // A few students of Grade 11 sat the closed quiz and it has been marked.
            var grade11Students = students.Where(s => s.Grade == grade11.Name).Take(3).ToList();
            foreach (var student in grade11Students)
            {
                var marks = Rng.Next(4, 11);
                db.StudentQuizSubmissions.Add(new StudentQuizSubmission
                {
                    Quiz = quizClosed,
                    StudentId = db.Users.Local.First(u => u.Email == student.EmailAddress).Id,
                    StudentName = student.FullName,
                    SubmissionTime = quizClosed.StartTime.AddHours(Rng.Next(1, 20)),
                    IsSubmitted = true,
                    IsGraded = true,
                    ObtainedMarks = marks
                });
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
