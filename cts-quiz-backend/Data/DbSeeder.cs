using cts_quiz_backend.Models;
using Microsoft.EntityFrameworkCore;

namespace cts_quiz_backend.Data
{
    public static class DbSeeder
    {
        public static async Task SeedRolesAsync(QuizDbContext context)
        {
            // Seed Roles
            if (!await context.Roles.AnyAsync())
            {
                var roles = new List<Role>
                {
                    new Role { RoleName = "Admin" },
                    new Role { RoleName = "Host" },
                    new Role { RoleName = "Participant" }
                };

                context.Roles.AddRange(roles);
                await context.SaveChangesAsync();
                Console.WriteLine("✅ Roles seeded successfully");
            }

            // Seed Admin User
            if (!await context.Employees.AnyAsync(e => e.EmployeeId == "ADMIN001"))
            {
                var hash = BCrypt.Net.BCrypt.HashPassword("Admin@123");

                var adminEmployee = new Employee
                {
                    EmployeeId = "ADMIN001",
                    Email = "admin@quiz.com",
                    FirstName = "Admin",
                    LastName = "User",
                    PasswordHash = System.Text.Encoding.UTF8.GetBytes(hash),
                    PasswordSalt = Array.Empty<byte>(),
                    IsActive = true,
                    CreatedAtUtc = DateTime.UtcNow
                };

                context.Employees.Add(adminEmployee);
                await context.SaveChangesAsync();

                // Assign Admin role
                var adminRole = await context.Roles.FirstAsync(r => r.RoleName == "Admin");
                var employeeRole = new EmployeeRole
                {
                    EmployeeId = adminEmployee.EmployeeId,
                    RoleId = adminRole.RoleId,
                    AssignedAtUtc = DateTime.UtcNow
                };

                context.Employee_Roles.Add(employeeRole);
                await context.SaveChangesAsync();

                Console.WriteLine("✅ Admin user created with credentials:");
                Console.WriteLine("   EmployeeId: ADMIN001");
                Console.WriteLine("   Password: Admin@123");
            }
        }

        public static async Task SeedFeedbackDataAsync(QuizDbContext context)
        {
            // Only seed if no feedback data exists
            if (await context.QuizFeedbacks.AnyAsync())
            {
                Console.WriteLine("⏭️  Feedback data already exists. Skipping...");
                return;
            }

            // Create sample quiz IDs (assuming some quizzes exist or will exist)
            var sampleQuizIds = new[] { 1, 2, 3, 4, 5 };
            var participantIds = new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 };
            var emojis = new[] { "😊", "😍", "🤔", "😢", "😡", "👍", "❤️", "🎉", "🔥", "💯" };
            var comments = new[]
            {
                "Great quiz! Very informative.",
                "Loved the interactive questions.",
                "Could be more challenging.",
                "Perfect difficulty level.",
                "Really enjoyed this quiz!",
                "Questions were well structured.",
                "Good learning experience.",
                "Some questions were confusing.",
                "Excellent content and format.",
                "Would recommend to others!",
                "Very engaging quiz format.",
                "Clear and concise questions.",
                "Fun and educational!",
                "Well designed quiz.",
                "Great job on the quiz!"
            };

            var random = new Random(42); // Fixed seed for consistent data
            var feedbacks = new List<QuizFeedback>();

            // Generate 50 feedback entries
            for (int i = 0; i < 50; i++)
            {
                var feedback = new QuizFeedback
                {
                    QuizId = sampleQuizIds[random.Next(sampleQuizIds.Length)],
                    ParticipantId = participantIds[random.Next(participantIds.Length)],
                    Rating = random.Next(3, 6), // Ratings between 3-5 for positive bias
                    Comments = random.NextDouble() < 0.7 ? comments[random.Next(comments.Length)] : null,
                    EmojiReaction = random.NextDouble() < 0.8 ? emojis[random.Next(emojis.Length)] : null,
                    CreatedAt = DateTime.UtcNow.AddDays(-random.Next(0, 30)).AddHours(-random.Next(0, 24))
                };

                feedbacks.Add(feedback);
            }

            // Add some specific high-quality feedback
            feedbacks.AddRange(new[]
            {
                new QuizFeedback
                {
                    QuizId = 1,
                    ParticipantId = 1,
                    Rating = 5,
                    Comments = "Outstanding quiz! The questions were well-crafted and really tested my knowledge effectively.",
                    EmojiReaction = "🎉",
                    CreatedAt = DateTime.UtcNow.AddDays(-1)
                },
                new QuizFeedback
                {
                    QuizId = 1,
                    ParticipantId = 2,
                    Rating = 4,
                    Comments = "Very good quiz overall. I learned a lot from the explanations.",
                    EmojiReaction = "👍",
                    CreatedAt = DateTime.UtcNow.AddDays(-2)
                },
                new QuizFeedback
                {
                    QuizId = 2,
                    ParticipantId = 3,
                    Rating = 5,
                    Comments = "Fantastic experience! The quiz format was engaging and educational.",
                    EmojiReaction = "💯",
                    CreatedAt = DateTime.UtcNow.AddDays(-3)
                }
            });

            context.QuizFeedbacks.AddRange(feedbacks);
            await context.SaveChangesAsync();
            Console.WriteLine($"📊 Seeded {feedbacks.Count} feedback entries successfully");
        }
    }
}