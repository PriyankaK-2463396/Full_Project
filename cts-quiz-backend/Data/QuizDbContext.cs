using System;
using Microsoft.EntityFrameworkCore;
using cts_quiz_backend.Models;

namespace cts_quiz_backend.Data
{
    public partial class QuizDbContext : DbContext
    {
        public QuizDbContext() { }

        public QuizDbContext(DbContextOptions<QuizDbContext> options)
            : base(options) { }

        // ===== Authentication & User Management DbSets =====
        public virtual DbSet<Employee> Employees { get; set; }
        public virtual DbSet<EmployeeRole> Employee_Roles { get; set; }
        public virtual DbSet<Role> Roles { get; set; }
        public virtual DbSet<User> Users { get; set; }

        // ===== Quiz Structure DbSets =====
        public virtual DbSet<Template> Templates { get; set; }
        public virtual DbSet<Quize> Quizes { get; set; }
        public virtual DbSet<Question> Questions { get; set; }
        public virtual DbSet<Option> Options { get; set; }

        // ===== Quiz Session DbSets =====
        public virtual DbSet<QuizSession> QuizSessions { get; set; }
        public virtual DbSet<SessionQuestion> SessionQuestions { get; set; }
        public virtual DbSet<Publish> Publishes { get; set; }
        public virtual DbSet<Participant> Participants { get; set; }
        public virtual DbSet<Response> Responses { get; set; }

        // ===== Feedback, Polls & Surveys DbSets =====
        public virtual DbSet<QuizFeedback> QuizFeedbacks { get; set; }
        public virtual DbSet<Poll> Polls { get; set; }
        public virtual DbSet<PollOption> PollOptions { get; set; }
        public virtual DbSet<PollResponse> PollResponses { get; set; }
        public virtual DbSet<Survey> Surveys { get; set; }
        public virtual DbSet<SurveyQuestion> SurveyQuestions { get; set; }
        public virtual DbSet<SurveyQuestionOption> SurveyQuestionOptions { get; set; }
        public virtual DbSet<SurveyResponse> SurveyResponses { get; set; }

        // ===== Leaderboard DbSet =====
        public virtual DbSet<Leaderboard> Leaderboards { get; set; }

        // ===== Theme DbSets =====
        public virtual DbSet<Theme> Themes { get; set; }
        public virtual DbSet<SessionTheme> SessionThemes { get; set; }
        public virtual DbSet<HostTheme> HostThemes { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // ===== Employee Entity Configuration =====
            modelBuilder.Entity<Employee>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Id).ValueGeneratedOnAdd();
                entity.HasIndex(e => e.EmployeeId).IsUnique();
                entity.HasIndex(e => e.Email).IsUnique();
                entity.Property(e => e.EmployeeId).HasMaxLength(450).IsRequired();
                entity.Property(e => e.Email).HasMaxLength(256).IsRequired();
                entity.Property(e => e.FirstName).HasMaxLength(100);
                entity.Property(e => e.LastName).HasMaxLength(100);
                entity.Property(e => e.IsActive).HasDefaultValue(true);
                entity.Property(e => e.CreatedAtUtc).HasDefaultValueSql("(sysutcdatetime())");
                entity.Property(e => e.PasswordHash).HasMaxLength(500);
                entity.Property(e => e.PasswordSalt).HasMaxLength(500);
            });

            // ===== Role Entity Configuration =====
            modelBuilder.Entity<Role>(entity =>
            {
                entity.HasKey(e => e.RoleId).HasName("PK_roles");
                entity.HasIndex(e => e.RoleName, "UQ_roles_role_name").IsUnique();
                entity.Property(e => e.RoleName).HasMaxLength(200).IsUnicode(false);
            });

            // ===== EmployeeRole Entity Configuration =====
            modelBuilder.Entity<EmployeeRole>(entity =>
            {
                entity.HasKey(e => e.EmployeeRoleId);
                entity.ToTable("Employee_Roles");
                entity.HasIndex(e => new { e.EmployeeId, e.RoleId }, "UQ_Employee_Roles").IsUnique();
                entity.Property(e => e.EmployeeRoleId).HasColumnName("Id");
                entity.Property(e => e.AssignedAtUtc).HasColumnName("AssignedAtUtc").HasDefaultValueSql("(sysdatetime())");

                entity.HasOne(d => d.Employee)
                    .WithMany(p => p.EmployeeRoles)
                    .HasForeignKey(d => d.EmployeeId)
                    .HasPrincipalKey(p => p.EmployeeId)
                    .OnDelete(DeleteBehavior.Cascade)
                    .HasConstraintName("FK_Employee_Roles_Employee");

                entity.HasOne(d => d.Role)
                    .WithMany(p => p.EmployeeRoles)
                    .HasForeignKey(d => d.RoleId)
                    .OnDelete(DeleteBehavior.Cascade)
                    .HasConstraintName("FK_Employee_Roles_Role");
            });

            // ===== User Entity Configuration =====
            modelBuilder.Entity<User>(entity =>
            {
                entity.HasKey(e => e.UserId).HasName("PK__Users__B9BE370F1234ABCD");
                entity.ToTable("Users");
                entity.Property(e => e.UserId).HasMaxLength(50).HasColumnName("user_id");
                entity.Property(e => e.EmployeeId).HasMaxLength(50).HasColumnName("employee_id");
                entity.Property(e => e.FirstName).HasMaxLength(100).HasColumnName("first_name");
                entity.Property(e => e.LastName).HasMaxLength(100).HasColumnName("last_name");
                entity.Property(e => e.Email).HasMaxLength(200).HasColumnName("email");
                entity.Property(e => e.Department).HasMaxLength(100).HasColumnName("department");
                entity.Property(e => e.Password).HasMaxLength(255).HasColumnName("password");
                entity.Property(e => e.Role).HasMaxLength(20).HasColumnName("role");
                entity.Property(e => e.IsActive).HasColumnName("is_active");
                entity.Property(e => e.CreatedAt).HasColumnType("datetime").HasColumnName("created_at");
                entity.Property(e => e.LastLogin).HasColumnType("datetime").HasColumnName("last_login");
                entity.HasIndex(e => e.EmployeeId).IsUnique();
                entity.HasIndex(e => e.Email).IsUnique();
            });

            // ===== Template Entity Configuration =====
            modelBuilder.Entity<Template>(entity =>
            {
                entity.HasKey(e => e.TemplateId);
                entity.ToTable("Templates");
                entity.Property(e => e.TemplateName).HasMaxLength(200);
                entity.Property(e => e.TemplateType).HasMaxLength(50);
                entity.Property(e => e.CreatedBy).HasMaxLength(100);
                entity.Property(e => e.Status).HasMaxLength(50).HasDefaultValue("Draft");
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
                entity.Property(e => e.UpdatedAt).HasDefaultValueSql("GETUTCDATE()");
            });

            // ===== Quiz Entity Configuration =====
            modelBuilder.Entity<Quize>(entity =>
            {
                entity.HasKey(e => e.QuizId);
                entity.ToTable("Quizes");
                entity.Property(e => e.QuizId).HasColumnName("quiz_id");
                entity.Property(e => e.TemplateId).HasColumnName("template_id");
                entity.Property(e => e.QuizNumber).HasColumnName("quiz_number");
                entity.Property(e => e.QuizName).HasColumnName("quiz_name");
                entity.Property(e => e.Status).HasColumnName("status");
                entity.Property(e => e.CreatedBy).HasColumnName("created_by");
                entity.Property(e => e.UpdatedBy).HasColumnName("updated_by");
                entity.Property(e => e.CreatedAt).HasColumnName("created_at");
                entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
                entity.Property(e => e.QuizName).HasMaxLength(200);
                entity.Property(e => e.QuizNumber).HasMaxLength(100);
                entity.Property(e => e.Status).HasMaxLength(50);
                entity.Property(e => e.CreatedBy).HasMaxLength(100);
                entity.Property(e => e.UpdatedBy).HasMaxLength(100);
            });

            // ===== Question Entity Configuration =====
            modelBuilder.Entity<Question>(entity =>
            {
                entity.HasKey(e => e.QuestionId);
                entity.ToTable("Questions");
                entity.Property(e => e.QuestionId).HasColumnName("question_id");
                entity.Property(e => e.QuizId).HasColumnName("quiz_id");
                entity.Property(e => e.QuestionText).HasColumnName("question_text");
                entity.Property(e => e.QuestionType).HasColumnName("question_type");
                entity.Property(e => e.Category).HasColumnName("category");
                entity.Property(e => e.DifficultyLevel).HasColumnName("difficulty_level");
                entity.Property(e => e.Status).HasColumnName("status");
                entity.Property(e => e.CreatedBy).HasColumnName("created_by");
                entity.Property(e => e.UpdatedBy).HasColumnName("updated_by");
                entity.Property(e => e.CreatedAt).HasColumnName("created_at");
                entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
                entity.Property(e => e.Tags).HasColumnName("Tags");
                entity.Property(e => e.TimerSeconds).HasColumnName("timer_seconds");
                entity.Property(e => e.QuestionType).HasMaxLength(50);
                entity.Property(e => e.Category).HasMaxLength(100);
                entity.Property(e => e.DifficultyLevel).HasMaxLength(20);
                entity.Property(e => e.Status).HasMaxLength(50);
                entity.Property(e => e.CreatedBy).HasMaxLength(100);
                
                // ✅ Add foreign key relationship
                entity.HasOne(d => d.Quiz)
                    .WithMany(p => p.Questions)
                    .HasForeignKey(d => d.QuizId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // ===== Option Entity Configuration =====
            modelBuilder.Entity<Option>(entity =>
            {
                entity.HasKey(e => e.OptionId);
                entity.ToTable("Options");
                entity.Property(e => e.OptionId).HasColumnName("option_id");
                entity.Property(e => e.QuestionId).HasColumnName("question_id");
                entity.Property(e => e.OptionText).HasColumnName("option_text");
                entity.Property(e => e.IsCorrect).HasColumnName("is_correct");
                
                entity.HasOne(d => d.Question)
                    .WithMany(p => p.Options)
                    .HasForeignKey(d => d.QuestionId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // ===== QuizSession Entity Configuration =====
            modelBuilder.Entity<QuizSession>(entity =>
            {
                entity.HasKey(e => e.SessionId);
                entity.ToTable("QuizSession");
                // Column names match database PascalCase convention (not snake_case)
                entity.Property(e => e.SessionId).HasColumnName("SessionId");
                entity.Property(e => e.QuizId).HasColumnName("QuizId");
                entity.Property(e => e.SurveyId).HasColumnName("SurveyId");
                entity.Property(e => e.PollId).HasColumnName("PollId");
                entity.Property(e => e.HostId).HasColumnName("HostId").HasMaxLength(100);
                entity.Property(e => e.SessionCode).HasColumnName("SessionCode").HasMaxLength(50);
                entity.Property(e => e.StartedAt).HasColumnName("StartedAt");
                entity.Property(e => e.EndedAt).HasColumnName("EndedAt");
                entity.Property(e => e.Status).HasColumnName("Status").HasMaxLength(50);
                
                // Add foreign key relationship to Quiz
                entity.HasOne(d => d.Quiz)
                    .WithMany()
                    .HasForeignKey(d => d.QuizId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // ===== Participant Entity Configuration =====
            modelBuilder.Entity<Participant>(entity =>
            {
                entity.HasKey(e => e.ParticipantId);
                entity.ToTable("Participants");
                entity.Property(e => e.Nickname).HasMaxLength(100);
                entity.Property(e => e.EmployeeId).HasMaxLength(100);
                entity.HasOne(d => d.Session)
                    .WithMany(p => p.Participants)
                    .HasForeignKey(d => d.SessionId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // ===== Response Entity Configuration =====
            modelBuilder.Entity<Response>(entity =>
            {
                entity.HasKey(e => e.ResponseId);
                entity.ToTable("Responses");
                entity.Property(e => e.TimeTaken).HasPrecision(18, 2);
                entity.HasOne(d => d.Participant)
                    .WithMany(p => p.Responses)
                    .HasForeignKey(d => d.ParticipantId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // ===== SessionQuestion Entity Configuration =====
            modelBuilder.Entity<SessionQuestion>(entity =>
            {
                entity.HasKey(e => e.SessionQuestionId);
                entity.ToTable("Session_Questions");
            });

            // ===== Publish Entity Configuration =====
            modelBuilder.Entity<Publish>(entity =>
            {
                entity.HasKey(e => e.PublishId);
                entity.ToTable("Publish");
                // Column names match database PascalCase convention
                entity.Property(e => e.PublishId).HasColumnName("PublishId");
                entity.Property(e => e.QuizId).HasColumnName("QuizId");
                entity.Property(e => e.QuestionId).HasColumnName("QuestionId");
                entity.Property(e => e.SessionId).HasColumnName("SessionId");
                entity.Property(e => e.HostId).HasColumnName("HostId").HasMaxLength(100);
                entity.Property(e => e.PublishedBy).HasColumnName("PublishedBy").HasMaxLength(100);
                entity.Property(e => e.DateOfCorrection).HasColumnName("DateOfCorrection");
                entity.Property(e => e.TimeStamp).HasColumnName("TimeStamp");
                entity.Property(e => e.Status).HasColumnName("Status").HasMaxLength(50);
                entity.Property(e => e.Timer).HasColumnName("Timer");
                
                // Configure foreign key relationships properly
                entity.HasOne(d => d.Quiz)
                    .WithMany(p => p.Publishes)
                    .HasForeignKey(d => d.QuizId)
                    .OnDelete(DeleteBehavior.Cascade)
                    .HasConstraintName("FK_Publish_Quiz");
                    
                // Remove the Question relationship since it's causing conflicts
                // entity.HasOne(d => d.Question)
                //     .WithMany()
                //     .HasForeignKey(d => d.QuestionId)
                //     .OnDelete(DeleteBehavior.SetNull);
            });

            // ===== Poll Entity Configuration =====
            modelBuilder.Entity<Poll>(entity =>
            {
                entity.HasKey(e => e.PollId);
                entity.Property(e => e.PollId).ValueGeneratedOnAdd();
                entity.Property(e => e.PollTitle).HasMaxLength(500).IsRequired();
                entity.Property(e => e.PollQuestion).HasMaxLength(1000).IsRequired();
                entity.Property(e => e.CreatedAt)
                    .HasDefaultValueSql("GETUTCDATE()")
                    .ValueGeneratedOnAdd();
                // Let EF conventions handle SessionId column mapping and relationships
            });

            // ===== PollOption Entity Configuration =====
            modelBuilder.Entity<PollOption>(entity =>
            {
                entity.HasKey(e => e.OptionId);
                entity.Property(e => e.OptionId).ValueGeneratedOnAdd();
                entity.Property(e => e.OptionLabel).HasMaxLength(500).IsRequired();
                entity.HasOne(d => d.Poll)
                    .WithMany(p => p.PollOptions)
                    .HasForeignKey(d => d.PollId);
            });

            // ===== PollResponse Entity Configuration =====
            modelBuilder.Entity<PollResponse>(entity =>
            {
                entity.HasKey(e => e.PollResponseId);
                entity.Property(e => e.PollResponseId).ValueGeneratedOnAdd();
                
                // Configure relationships with proper cascade delete behavior
                entity.HasOne(d => d.Poll)
                    .WithMany(p => p.PollResponses)
                    .HasForeignKey(d => d.PollId)
                    .OnDelete(DeleteBehavior.Cascade);
                    
                entity.HasOne(d => d.Option)
                    .WithMany()
                    .HasForeignKey(d => d.OptionId)
                    .OnDelete(DeleteBehavior.NoAction); // Use NoAction to avoid cascade conflicts
                    
                entity.HasOne(d => d.Participant)
                    .WithMany()
                    .HasForeignKey(d => d.ParticipantId)
                    .OnDelete(DeleteBehavior.NoAction); // Use NoAction to avoid cascade conflicts
                    
                entity.HasOne(d => d.QuizSession)
                    .WithMany()
                    .HasForeignKey(d => d.QuizSessionId)
                    .OnDelete(DeleteBehavior.NoAction); // Use NoAction to avoid cascade conflicts
            });

            // ===== Survey Entity Configuration =====
            modelBuilder.Entity<Survey>(entity =>
            {
                entity.HasKey(e => e.SurveyId);
                entity.Property(e => e.SurveyId).ValueGeneratedOnAdd();
                entity.Property(e => e.QuizSessionId).HasColumnName("quiz_session_id");
                entity.Property(e => e.Title).HasMaxLength(500).IsRequired();
                entity.Property(e => e.Description).HasMaxLength(2000);
                
                // Add foreign key relationship to QuizSession - NO ACTION to avoid cascade cycles
                entity.HasOne(d => d.QuizSession)
                    .WithMany()
                    .HasForeignKey(d => d.QuizSessionId)
                    .OnDelete(DeleteBehavior.NoAction);
            });

            // ===== SurveyQuestion Entity Configuration =====
            modelBuilder.Entity<SurveyQuestion>(entity =>
            {
                entity.HasKey(e => e.SurveyQuestionId);
                entity.Property(e => e.SurveyQuestionId).ValueGeneratedOnAdd();
                entity.Property(e => e.QuizSessionId).HasColumnName("quiz_session_id");
                entity.Property(e => e.QuestionText).HasMaxLength(1000).IsRequired();
                
                // Add foreign key relationship to QuizSession - NO ACTION to avoid cascade cycles
                entity.HasOne(d => d.QuizSession)
                    .WithMany()
                    .HasForeignKey(d => d.QuizSessionId)
                    .OnDelete(DeleteBehavior.NoAction);
            });

            // ===== SurveyQuestionOption Entity Configuration =====
            modelBuilder.Entity<SurveyQuestionOption>(entity =>
            {
                entity.HasKey(e => e.OptionId);
                entity.Property(e => e.OptionId).ValueGeneratedOnAdd();
                entity.Property(e => e.OptionText).HasMaxLength(500).IsRequired();
            });

            // ===== SurveyResponse Entity Configuration =====
            modelBuilder.Entity<SurveyResponse>(entity =>
            {
                entity.HasKey(e => e.ResponseId);
                entity.Property(e => e.ResponseId).ValueGeneratedOnAdd();
                entity.Property(e => e.QuizSessionId).HasColumnName("quiz_session_id");
                entity.Property(e => e.ParticipantId).HasMaxLength(100).IsRequired();
                entity.Property(e => e.ResponseNumber).HasColumnType("decimal(18,2)");
                
                // Add foreign key relationship to QuizSession - NO ACTION to avoid cascade cycles
                entity.HasOne(d => d.QuizSession)
                    .WithMany()
                    .HasForeignKey(d => d.QuizSessionId)
                    .OnDelete(DeleteBehavior.NoAction);
            });

            // ===== QuizFeedback Entity Configuration =====
            modelBuilder.Entity<QuizFeedback>(entity =>
            {
                entity.HasKey(e => e.FeedbackId);
                entity.Property(e => e.FeedbackId).ValueGeneratedOnAdd();
                entity.Property(e => e.Comments).HasMaxLength(2000);
                
                // Configure EmojiReaction for Unicode support (emojis)
                entity.Property(e => e.EmojiReaction)
                    .HasMaxLength(10)
                    .IsUnicode(true)
                    .HasColumnType("NVARCHAR(10)");
            });

            // ===== Leaderboard Entity Configuration =====
            modelBuilder.Entity<Leaderboard>(entity =>
            {
                entity.HasKey(e => e.LeaderboardId);
                entity.Property(e => e.LeaderboardId).ValueGeneratedOnAdd();
                entity.Property(e => e.ParticipantId).HasMaxLength(100).IsRequired();
                entity.Property(e => e.ParticipantName).HasMaxLength(200).IsRequired();
                entity.Property(e => e.LastUpdated).HasDefaultValueSql("(sysutcdatetime())");
                entity.HasOne(d => d.QuizSession)
                    .WithMany()
                    .HasForeignKey(d => d.QuizSessionId);
            });

            // ===== Sequence Configuration =====
            modelBuilder.HasSequence<int>("QuizSerialSeq");

            OnModelCreatingPartial(modelBuilder);
        }

        partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
    }
}