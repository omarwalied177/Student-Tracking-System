using Microsoft.AspNetCore.Identity;
using StudentTrackingSystem.DAL.Data.Contexts;
using StudentTrackingSystem.DAL.Data.Models;
using StudentTrackingSystem.DAL.Models;

namespace StudentTrackingSystem.DAL.Data
{
    /// <summary>
    /// Synthetic school data for the demo profile: four grades, six subjects, six teachers,
    /// thirty-two students with parents, ten assignments with a spread of marks, late and missing
    /// hand-ins, a month of attendance and three quizzes with submissions.
    /// Everything here is invented. It runs once, and only when the database has no grades yet.
    /// </summary>
    public static class DemoDataSeeder
    {
        private static readonly Random Rng = new Random(20261216);

        private static readonly string[] FirstNames =
        {
            "Ahmed", "Mona", "Youssef", "Salma", "Omar", "Hana", "Ali", "Nada", "Hassan", "Mariam",
            "Tarek", "Aya", "Khaled", "Dina", "Mostafa", "Farida", "Amr", "Sara", "Hossam", "Rana",
            "Mahmoud", "Nour", "Karim", "Yasmin", "Sherif", "Layla", "Hazem", "Amina", "Bassem", "Dalia",
            "Islam", "Menna"
        };

        private static readonly string[] LastNames =
        {
            "Ibrahim", "Kamal", "Fahmy", "Nabil", "Rashad", "Sabry", "Zaki", "Helmy", "Abdelaziz", "Mostafa",
            "El-Sayed", "Shawky", "Hegazy", "Mansour", "Farouk"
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

            // Four grades, two subjects each.
            var grade9 = new Grade { Name = "Grade 9" };
            var grade10 = new Grade { Name = "Grade 10" };
            var grade11 = new Grade { Name = "Grade 11" };
            var grade12 = new Grade { Name = "Grade 12" };
            db.Grades.AddRange(grade9, grade10, grade11, grade12);

            var mathematics = new Subject { Name = "Mathematics", Grade = grade9 };
            var science = new Subject { Name = "Science", Grade = grade9 };
            var algebra = new Subject { Name = "Algebra", Grade = grade10 };
            var physics = new Subject { Name = "Physics", Grade = grade10 };
            var chemistry = new Subject { Name = "Chemistry", Grade = grade11 };
            var biology = new Subject { Name = "Biology", Grade = grade11 };
            var english = new Subject { Name = "English", Grade = grade12 };
            var computerScience = new Subject { Name = "Computer Science", Grade = grade12 };
            db.Subjects.AddRange(mathematics, science, algebra, physics, chemistry, biology, english, computerScience);

            // Teachers: an account for signing in, and a directory row with the subject they teach.
            var teacherSeeds = new (string Name, string Email, string Gender, Subject Subject)[]
            {
                ("Sara Hassan", "sara.hassan@demo.school", "Female", mathematics),
                ("Mahmoud Adel", "mahmoud.adel@demo.school", "Male", science),
                ("Nour El-Sayed", "nour.elsayed@demo.school", "Female", algebra),
                ("Karim Fathy", "karim.fathy@demo.school", "Male", physics),
                ("Hala Mostafa", "hala.mostafa@demo.school", "Female", chemistry),
                ("Tarek Shawky", "tarek.shawky@demo.school", "Male", biology),
                ("Dina Farouk", "dina.farouk@demo.school", "Female", english),
                ("Bassem Hegazy", "bassem.hegazy@demo.school", "Male", computerScience)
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
            for (var i = 0; i < 16; i++)
            {
                var parent = new Parent
                {
                    FullName = $"{FirstNames[(i + 7) % FirstNames.Length]} {LastNames[(i + 3) % LastNames.Length]}",
                    EmailAddress = $"parent{i + 1}@demo.school",
                    PhoneNo = Phone(101 + i)
                };
                parents.Add(parent);
                db.Set<Parent>().Add(parent);
            }

            // Thirty-two students, eight in each grade.
            var gradeNames = new[] { grade9.Name, grade10.Name, grade11.Name, grade12.Name };
            var students = new List<Student>();
            for (var i = 0; i < 32; i++)
            {
                var first = FirstNames[i % FirstNames.Length];
                var last = LastNames[(i / 2) % LastNames.Length];
                var email = $"student{i + 1}@demo.school";

                var user = NewUser(email, first, last, hasher, password);
                db.Users.Add(user);
                db.UserRoles.Add(new IdentityUserRole<string> { RoleId = Consts.Constants.StudentRoleId, UserId = user.Id });

                var student = new Student
                {
                    FullName = $"{first} {last}",
                    DateOfBirth = today.AddYears(-15 - (i % 4)).AddDays(-Rng.Next(0, 300)),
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

            // Assignments: a mix of still-open work and work that has closed, with different totals.
            var assignmentSeeds = new (string Title, string Description, Subject Subject, int DueInDays, int TotalMarks)[]
            {
                ("Algebra worksheet 3", "Solve the attached exercises on quadratic equations and show your working.", algebra, -6, 20),
                ("Geometry project", "Build a small model that demonstrates the Pythagorean theorem.", algebra, 5, 30),
                ("Newton's laws lab report", "Write up the experiment from Tuesday's lab, with the measurements table.", physics, -3, 25),
                ("Electric circuits problem set", "Solve problems 1 to 12 from the chapter handout.", physics, 7, 15),
                ("Cell structure diagram", "Draw and label a plant cell and an animal cell.", biology, -10, 20),
                ("Periodic table quiz review", "Answer the review sheet before the quiz on Friday.", chemistry, -1, 10),
                ("Essay: a book that changed my mind", "Six hundred words, typed, with one source.", english, 9, 25),
                ("Recursion exercises", "Write the four functions from the sheet, with a short explanation of each.", computerScience, 3, 20),
                ("Fractions revision", "Complete the revision sheet and check your answers.", mathematics, -8, 15),
                ("Forces and motion summary", "One page of notes on the chapter, in your own words.", science, 2, 10)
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

            // Submissions. Each class has its own habits: most hand work in, a few miss it, a few are late.
            // Nothing is dated in the future, and marked work keeps a spread of marks rather than a neat band.
            var marksSpread = new[] { 0.52, 0.61, 0.68, 0.72, 0.75, 0.79, 0.82, 0.86, 0.90, 0.94, 0.97 };
            foreach (var assignment in assignments)
            {
                var classmates = students.Where(s => s.Grade == assignment.Grade?.Name).ToList();
                foreach (var student in classmates)
                {
                    // The first student is the one the demo signs in as, so their record is complete and marked.
                    var isDemoStudent = student == students[0];
                    var submitted = isDemoStudent || Rng.NextDouble() < 0.82;
                    var late = submitted && !isDemoStudent && assignment.DueDate < today && Rng.NextDouble() < 0.15;

                    var deadline = assignment.DueDate.Date < today ? assignment.DueDate.Date : today;
                    var submittedAt = deadline.AddDays(-Rng.Next(0, 3)).AddHours(Rng.Next(8, 21));
                    if (late)
                        submittedAt = assignment.DueDate.Date.AddDays(Rng.Next(1, 3)).AddHours(Rng.Next(8, 21));
                    if (submittedAt > DateTime.Now)
                        submittedAt = DateTime.Now.AddHours(-Rng.Next(1, 6));

                    var submission = new StudentAssignment
                    {
                        Assignment = assignment,
                        StudentId = db.Users.Local.First(u => u.Email == student.EmailAddress).Id,
                        IsSubmitted = submitted,
                        SubmissionDate = submitted ? submittedAt : null
                    };

                    var canBeMarked = submitted && assignment.DueDate < today;
                    if (canBeMarked && (isDemoStudent || Rng.NextDouble() < 0.85))
                    {
                        submission.IsGraded = true;
                        var share = isDemoStudent
                            ? 0.80 + Rng.NextDouble() * 0.15
                            : marksSpread[Rng.Next(marksSpread.Length)];
                        submission.ObtainedMarks = (int)Math.Round(assignment.TotalMarks * share);
                    }

                    db.StudentAssignments.Add(submission);
                }
            }

            // Attendance for the last month of school days. Each day gets its own rate so the daily chart
            // has shape: a plausible spread around the school's average, with the odd worse day.
            var schoolDays = 0;
            for (var day = 0; day < 40 && schoolDays < 20; day++)
            {
                var date = today.AddDays(-day);
                if (date.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday)
                    continue;

                schoolDays++;
                var dayRate = schoolDays % 5 == 4 ? 0.66 + Rng.NextDouble() * 0.08 : 0.78 + Rng.NextDouble() * 0.18;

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

            // Three quizzes: one open now, one that closed and was marked, one closed and not yet marked.
            var quizOpen = new Quiz
            {
                Name = "Quadratic equations check",
                Grade = algebra.Grade,
                Subject = algebra,
                TotalMarks = 10,
                StartTime = today.AddDays(-1).AddHours(9),
                EndTime = today.AddDays(4).AddHours(18),
                IsActive = true,
                TeacherId = teacherUsers[2].Id,
                CreatedAt = today.AddDays(-3)
            };
            var quizClosed = new Quiz
            {
                Name = "Newton's laws short quiz",
                Grade = physics.Grade,
                Subject = physics,
                TotalMarks = 10,
                StartTime = today.AddDays(-9).AddHours(9),
                EndTime = today.AddDays(-6).AddHours(18),
                IsActive = false,
                TeacherId = teacherUsers[3].Id,
                CreatedAt = today.AddDays(-11)
            };
            var quizMarking = new Quiz
            {
                Name = "Cell structure short answers",
                Grade = biology.Grade,
                Subject = biology,
                TotalMarks = 10,
                StartTime = today.AddDays(-5).AddHours(9),
                EndTime = today.AddDays(-2).AddHours(18),
                IsActive = false,
                TeacherId = teacherUsers[5].Id,
                CreatedAt = today.AddDays(-7)
            };
            db.Quizzes.AddRange(quizOpen, quizClosed, quizMarking);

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
                },
                new QuizQuestion
                {
                    Quiz = quizMarking, QuestionType = QuestionType.Essay,
                    QuestionText = "Name two organelles found in a plant cell but not in an animal cell."
                }
            };
            db.QuizQuestions.AddRange(questions);

            // Submissions for the closed quizzes: one marked, one waiting for the teacher.
            var physicsClass = students.Where(s => s.Grade == physics.Grade.Name).Take(5).ToList();
            foreach (var student in physicsClass)
            {
                db.StudentQuizSubmissions.Add(new StudentQuizSubmission
                {
                    Quiz = quizClosed,
                    StudentId = db.Users.Local.First(u => u.Email == student.EmailAddress).Id,
                    StudentName = student.FullName,
                    SubmissionTime = quizClosed.StartTime.AddHours(Rng.Next(1, 20)),
                    IsSubmitted = true,
                    IsGraded = true,
                    ObtainedMarks = Rng.Next(4, 11)
                });
            }

            var biologyClass = students.Where(s => s.Grade == biology.Grade.Name).Take(4).ToList();
            foreach (var student in biologyClass)
            {
                db.StudentQuizSubmissions.Add(new StudentQuizSubmission
                {
                    Quiz = quizMarking,
                    StudentId = db.Users.Local.First(u => u.Email == student.EmailAddress).Id,
                    StudentName = student.FullName,
                    SubmissionTime = quizMarking.StartTime.AddHours(Rng.Next(1, 20)),
                    IsSubmitted = true,
                    IsGraded = false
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
