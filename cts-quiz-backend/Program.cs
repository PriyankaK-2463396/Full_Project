using cts_quiz_backend.Hubs;
using cts_quiz_backend.Services.Implementations;
using cts_quiz_backend.Services.Interfaces;
using cts_quiz_backend.Services;
using cts_quiz_backend.Models;
using cts_quiz_backend.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// Database Context
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<QuizDbContext>(options =>
    options.UseSqlServer(connectionString));

// MVC with JSON camelCase serialization
builder.Services
    .AddControllersWithViews()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    });

// SignalR
builder.Services.AddSignalR();

// Register Quiz Services
builder.Services.AddScoped<IQuizService, QuizService>();
builder.Services.AddScoped<IQuestionService, QuestionService>();
builder.Services.AddScoped<IPublishService, PublishService>();
builder.Services.AddScoped<ISessionService, SessionService>();

// Register Business Services
builder.Services.AddScoped<IEmployeeService, EmployeeService>();
builder.Services.AddScoped<ITemplateService, TemplateService>();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IQuestionRepository, QuestionRepository>();
builder.Services.AddScoped<IEmployeeRepository, EmployeeRepository>(); // ✅ ADD THIS LINE

// Register Generic Repository
builder.Services.AddScoped(typeof(IRepository<>), typeof(Repository<>));

// Register Poll and Survey Services
builder.Services.AddScoped<IPollService, PollService>();
builder.Services.AddScoped<ISurveyService, SurveyService>();
builder.Services.AddScoped<IWordCloudService, WordCloudService>();
// Feedback service (no repository pattern needed)
builder.Services.AddScoped<IFeedbackService, FeedbackService>();

// Register Leaderboard Service
builder.Services.AddScoped<ILeaderboardService, LeaderboardService>();

// Register Theme Service
builder.Services.AddScoped<IThemeService, ThemeService>();
builder.Services.AddScoped<LeaderboardBroadcastService>();

// Register AI Services
builder.Services.AddHttpClient<cts_quiz_backend.Services.IGeminiApiService, cts_quiz_backend.Services.GeminiApiService>();
builder.Services.AddScoped<cts_quiz_backend.Services.IGeminiApiService, cts_quiz_backend.Services.GeminiApiService>();

// Register Repository Services
builder.Services.AddScoped<ITemplateRepository, TemplateRepository>();

// Register Background Services (configurable via `BackgroundServices` section in appsettings)
var bgServicesSection = builder.Configuration.GetSection("BackgroundServices");
if (bgServicesSection.GetValue<bool>("EnableSessionService", true))
{
    builder.Services.AddHostedService<QuizSessionBackgroundService>(); // automatic session completion
}
if (bgServicesSection.GetValue<bool>("EnableTimerService", true))
{
    builder.Services.AddHostedService<QuizTimerBackgroundService>(); // auto-mode timer management
}

// CORS Policy
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAngularClient", policy =>
    {
        policy.WithOrigins("http://localhost:4200")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

// JWT Authentication
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        var jwt = builder.Configuration.GetSection("Jwt");
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwt["Issuer"],
            ValidAudience = jwt["Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Convert.FromBase64String(jwt["Key"]!)),
            RoleClaimType = ClaimTypes.Role,
            NameClaimType = ClaimTypes.NameIdentifier,
            ClockSkew = TimeSpan.Zero
        };
        
        // ✅ FIX: Configure JWT for SignalR - extract token from query string OR Bearer header
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var path = context.HttpContext.Request.Path;
                var isSignalRHub = path.StartsWithSegments("/quizSessionHub") || path.StartsWithSegments("/themeHub");
                
                if (isSignalRHub)
                {
                    // Try to get token from query string first (WebSocket connections)
                    var accessToken = context.Request.Query["access_token"].ToString();
                    
                    // If no token in query string, try Bearer header
                    if (string.IsNullOrEmpty(accessToken))
                    {
                        var authHeader = context.Request.Headers["Authorization"].ToString();
                        if (authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                        {
                            accessToken = authHeader.Substring("Bearer ".Length).Trim();
                        }
                    }
                    
                    if (!string.IsNullOrEmpty(accessToken))
                    {
                        context.Token = accessToken;
                        Console.WriteLine($"[JWT Auth] Token extracted for {path}: Token length = {accessToken.Length}");
                    }
                    else
                    {
                        Console.WriteLine($"[JWT Auth] No token found for {path}");
                    }
                }
                
                return Task.CompletedTask;
            }
        };
    });

// Authorization Policies
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("IsAdmin", p => p.RequireRole("Admin"));
    options.AddPolicy("IsHost", p => p.RequireRole("Host"));
    options.AddPolicy("IsParticipant", p => p.RequireRole("Participant"));
});

var app = builder.Build();

// ✅ Ensure database is created and seeded
using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<QuizDbContext>();
    
    try
    {
        // Ensure database is created
        await context.Database.EnsureCreatedAsync();
        Console.WriteLine("✅ Database ensured created");
        
        await DbSeeder.SeedRolesAsync(context);
        await DbSeeder.SeedFeedbackDataAsync(context);
        Console.WriteLine("✅ Database seeding completed");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"❌ Database seeding failed: {ex.Message}");
        Console.WriteLine($"Stack trace: {ex.StackTrace}");
    }
}

// Error handling and HSTS
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseStaticFiles();
app.UseRouting();

// CORS must come before Authentication/Authorization
app.UseCors("AllowAngularClient");

// Add inline middleware to log ALL requests
app.Use(async (context, next) =>
{
    Console.WriteLine($"[GLOBAL] Request: {context.Request.Method} {context.Request.Path}");
    await next();
});

// Request logging middleware (for debugging) - AFTER CORS
app.UseMiddleware<cts_quiz_backend.Middleware.RequestLoggingMiddleware>();

app.UseAuthentication();
app.UseAuthorization();

// Map API Controllers (REQUIRED for [ApiController] routes)
app.MapControllers();

// Map MVC routes
app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}"); // ✅ ADD THIS LINE

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// Map SignalR Hub
app.MapHub<QuizSessionHub>("/quizSessionHub");
app.MapHub<ThemeHub>("/themeHub");

app.Run();
