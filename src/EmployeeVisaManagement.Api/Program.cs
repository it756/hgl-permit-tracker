using EmployeeVisaManagement.Infrastructure.Data;
using EmployeeVisaManagement.Infrastructure.Identity.Services;
using EmployeeVisaManagement.Infrastructure.Identity;
using EmployeeVisaManagement.Infrastructure.Repositories;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.OpenApi.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Reflection;
using EmployeeVisaManagement.Application.Interfaces;
using System.Text;
using EmployeeVisaManagement.Infrastructure.Services;
using System.Threading.RateLimiting;
using Scalar.AspNetCore;
using System.Text.Json.Serialization;
using System.Diagnostics;
using System.Net;
using System.Security.Claims;
using EmployeeVisaManagement.Api.Middleware;
using EmployeeVisaManagement.Api.Logging;
using EmployeeVisaManagement.Application.Behaviors;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.DataProtection;
using MediatR;
using Serilog;
using Serilog.Events;

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .Enrich.FromLogContext()
    .WriteTo.Console(new UtcJsonFormatter())
    .CreateBootstrapLogger();

try
{
var builder = WebApplication.CreateBuilder(args);
var dataProtection = builder.Services.AddDataProtection()
    .SetApplicationName("EmployeeVisaManagement");
var keyRingPath = builder.Configuration["DataProtection:KeyRingPath"];
if (string.IsNullOrWhiteSpace(keyRingPath) && !builder.Environment.IsDevelopment())
{
    throw new InvalidOperationException(
        "Production requires DataProtection:KeyRingPath to persist ASP.NET Core Data Protection keys.");
}

if (!string.IsNullOrWhiteSpace(keyRingPath))
{
    Directory.CreateDirectory(keyRingPath);
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keyRingPath));
}

builder.Services.AddSerilog((services, loggerConfiguration) => loggerConfiguration
    .ReadFrom.Services(services)
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .MinimumLevel.Override("System", LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Database.Command", LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("Application", "EmployeeVisaManagement.Api")
    .Enrich.WithProperty("Environment", builder.Environment.EnvironmentName)
    .WriteTo.Console(new UtcJsonFormatter()));

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
    var configuredProxies = builder.Configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>();
    if (configuredProxies is { Length: > 0 })
    {
        options.KnownProxies.Clear();
        options.KnownNetworks.Clear();
        foreach (var proxy in configuredProxies)
            if (IPAddress.TryParse(proxy, out var address))
                options.KnownProxies.Add(address);
    }
});

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");

//register dbcontext
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(connectionString));

//register MediatR
builder.Services.AddMediatR(configuration =>
{
    configuration.RegisterServicesFromAssembly(
        Assembly.Load("EmployeeVisaManagement.Application"));
});
builder.Services.AddTransient(typeof(IPipelineBehavior<,>), typeof(OperationLoggingBehavior<,>));
builder.Services.AddScoped<
    EmployeeVisaManagement.Application.Features.EmployeeSheetSync.Queries.PreviewEmployeeSheetSync.PreviewEmployeeSheetSyncHandler>();

//register identity
builder.Services.AddIdentityServices();
builder.Services.AddControllers().AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter());
    });
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
      Title = "Employee Visa Management API",
      Version = "v1",
    });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = @"Enter the JWT token obtained from POST /api/auth/login.

**How to Get a Token**
1. Use POST /api/auth/register to create an account
2. Use POST /api/auth/login with your credentials
3. Copy the 'accessToken' from the response
4. Click 'Authorize' and paste the token"
    });
    c.AddSecurityRequirement( new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

builder.Services.AddAuthentication(options =>
{
    //set jwt as default authentication scheme
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
    .AddJwtBearer(options =>
    {
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var userId = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                var tokenStamp = context.Principal?.FindFirst("security_stamp")?.Value;
                if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(tokenStamp))
                {
                    context.Fail("The access token is missing required identity data.");
                    return;
                }

                var userManager = context.HttpContext.RequestServices
                    .GetRequiredService<UserManager<ApplicationUser>>();
                var user = await userManager.FindByIdAsync(userId);
                var currentStamp = user is null
                    ? null
                    : await userManager.GetSecurityStampAsync(user);
                if (!string.Equals(tokenStamp, currentStamp, StringComparison.Ordinal))
                    context.Fail("The access token is no longer valid.");
            }
        };

        options.TokenValidationParameters = new TokenValidationParameters
        {

            //validate issuer(server that creates the)
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],

            //validate the reciepient 
            ValidateAudience = true,
            ValidAudience = builder.Configuration["Jwt:Audience"],

            //validate the signature using the signing key
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Secret"]!)),

            //make sure the token hasn't expired
            ValidateLifetime = true,

            // no clockskew means the toekn expires exactly when it supposed to expire no additional time
            ClockSkew = TimeSpan.Zero
        };
    });

builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy("PublicAuthPolicy", httpContext =>
        RateLimitPartition.GetSlidingWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString()
                ?? "unknown",
            factory: _ => new SlidingWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(15),
                SegmentsPerWindow = 5,
                QueueLimit = 0,
                AutoReplenishment = true
            }));

    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = (context, _) =>
    {
        var logger = context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
            .CreateLogger("EmployeeVisaManagement.Api.RateLimiting");
        logger.LogWarning(
            "{EventName} rejected a request from {ClientIp} for {Route}",
            "Security.RateLimit.Rejected",
            context.HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            context.HttpContext.GetEndpoint()?.DisplayName ?? "unknown");
        return ValueTask.CompletedTask;
    };
});

builder.Services.AddAuthorization();
builder.Services.AddCors(options => options.AddPolicy("Frontend", policy =>
{
    var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
    if (allowedOrigins.Length == 0 && builder.Environment.IsDevelopment())
        allowedOrigins = ["http://localhost:5173"];

    if (allowedOrigins.Length > 0)
        policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod().AllowCredentials();
}));

//dependency injection
builder.Services.AddScoped<IIdentityService, IdentityService>();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IContextRepository, ContextRepository>();
builder.Services.AddScoped<IEmployeeRepository, EmployeeRepository>();
builder.Services.AddScoped<IAuditLogRepository, AuditLogRepository>();
builder.Services.AddScoped<IEmployeeSheetProposalRepository, EmployeeSheetProposalRepository>();
builder.Services.AddScoped<IEmployeeSheetSyncRunRepository, EmployeeSheetSyncRunRepository>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<INotificationEmailSender, NotificationEmailSender>();
builder.Services.AddScoped<IPasswordResetService, PasswordResetService>();
builder.Services.AddScoped<IEmployeeExcelExporter, EmployeeExcelExporter>();
builder.Services.Configure<GoogleSheetsOptions>(
    builder.Configuration.GetSection(GoogleSheetsOptions.SectionName));
builder.Services.AddScoped<IGoogleSheetsGateway, GoogleSheetsGateway>();
builder.Services.AddSingleton<IEmployeeSheetSyncCheckLock>(
    new EmployeeSheetSyncCheckLock(connectionString!));
builder.Services.AddHostedService<EmployeeSheetSyncBackgroundService>();
builder.Services.Configure<NotificationEmailOptions>(
    builder.Configuration.GetSection(NotificationEmailOptions.SectionName));
builder.Services.AddHostedService<VisaExpiryNotificationBackgroundService>();


    // var app = builder.Build();
WebApplication app;

try
{
    app = builder.Build();
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.ToString());
    throw;
}

// Apply pending database migrations before seeding Identity roles
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider
        .GetRequiredService<ApplicationDbContext>();

    await dbContext.Database.MigrateAsync();
}

// Seed Identity roles after the database schema exists
await IdentityRoleSeeder.SeedAsync(app.Services, builder.Configuration);

app.UseForwardedHeaders();
app.UseSerilogRequestLogging(options =>
{
    options.MessageTemplate = "{EventName} HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {DurationMs:0.000} ms";
    options.GetMessageTemplateProperties = (context, requestPath, elapsed, statusCode) =>
    [
        new LogEventProperty("RequestMethod", new ScalarValue(context.Request.Method)),
        new LogEventProperty("RequestPath", new ScalarValue(requestPath)),
        new LogEventProperty("StatusCode", new ScalarValue(statusCode)),
        new LogEventProperty("DurationMs", new ScalarValue(elapsed))
    ];
    options.GetLevel = (context, _, exception) => exception is not null
        ? LogEventLevel.Error
        : context.Response.StatusCode >= StatusCodes.Status500InternalServerError
            ? LogEventLevel.Warning
            : context.Response.StatusCode >= StatusCodes.Status400BadRequest
                ? LogEventLevel.Warning
                : LogEventLevel.Information;
    options.EnrichDiagnosticContext = (diagnosticContext, context) =>
    {
        diagnosticContext.Set("EventName", "Http.Request.Completed");
        if (Activity.Current is null)
            diagnosticContext.Set("TraceId", context.TraceIdentifier);
        diagnosticContext.Set("ClientIp", context.Connection.RemoteIpAddress?.ToString() ?? "unknown");
        diagnosticContext.Set("UserId", context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous");
    };
});
app.UseExceptionHandler(errorApp => errorApp.Run(async context =>
{
    var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
    if (exception is not null && !OperationLoggingBehavior<object, object>.WasFailureLogged(exception))
    {
        var logger = context.RequestServices.GetRequiredService<ILoggerFactory>()
            .CreateLogger("EmployeeVisaManagement.Api.UnhandledException");
        logger.LogError(
            "{EventName} failed with {ExceptionType}; stack trace: {StackTrace}",
            "HttpRequest.UnhandledException", exception.GetType().FullName, exception.StackTrace);
    }

    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
    await context.Response.WriteAsJsonAsync(new
    {
        message = "An unexpected error occurred.",
        traceId = Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier
    });
}));

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    //app.MapOpenApi();
    app.MapSwagger("/openapi/{documentName}.json");
    app.MapScalarApiReference(options =>
    {
        options.WithOpenApiRoutePattern("/openapi/{documentName}.json");
    });
    // Swagger UI
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint(
            "/openapi/v1.json",
            "Employee Visa Management API v1");

        options.RoutePrefix = "swagger";
    });
    app.UseSwagger();
    //app.UseSwaggerUI(options =>
    //{
    //    options.SwaggerEndpoint(
    //        "/swagger/v1/swagger.json",
    //        "Employee Visa Management API v1");
    //});
}

app.UseHttpsRedirection();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRouting();
app.UseCors("Frontend");
app.UseAuthentication();
app.UseMiddleware<RequestLogContextMiddleware>();
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/health", async (
    ApplicationDbContext dbContext,
    ILoggerFactory loggerFactory,
    CancellationToken cancellationToken) =>
{
    try
    {
        var canConnect = await dbContext.Database.CanConnectAsync(cancellationToken);
        return canConnect
            ? Results.Json(new
            {
                status = "Healthy",
                database = "Connected"
            })
            : Results.Json(
                new
                {
                    status = "Unhealthy",
                    database = "Unavailable"
                },
                statusCode: StatusCodes.Status503ServiceUnavailable);
    }
    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
    {
        throw;
    }
    catch (Exception exception)
    {
        loggerFactory
            .CreateLogger("EmployeeVisaManagement.Api.Health")
            .LogWarning(
                exception,
                "{EventName} database connectivity check failed",
                "Health.Database.Unavailable");
        return Results.Json(
            new
            {
                status = "Unhealthy",
                database = "Unavailable"
            },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});
app.MapFallback(async context =>
{
    if (context.Request.Path.StartsWithSegments("/api"))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    var fileProvider = context.RequestServices
        .GetRequiredService<IWebHostEnvironment>()
        .WebRootFileProvider;

    var file = fileProvider.GetFileInfo("index.html");

    if (!file.Exists)
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    context.Response.ContentType = "text/html";
    await context.Response.SendFileAsync(file);
});
Log.Information("{EventName} started in {Environment}", "Application.Host.Started", app.Environment.EnvironmentName);
await app.RunAsync();
Log.Information("{EventName} stopped cleanly", "Application.Host.Stopped");
}
catch (Exception exception)
{
    Log.Fatal(
        "{EventName} terminated with {ExceptionType}; stack trace: {StackTrace}",
        "Application.Host.Terminated", exception.GetType().FullName, exception.StackTrace);
    Environment.ExitCode = 1;
}
finally
{
    Log.CloseAndFlush();
}
